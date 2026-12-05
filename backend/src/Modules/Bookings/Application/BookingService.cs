using Microsoft.EntityFrameworkCore;
using Najm.BuildingBlocks.Domain;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.Modules.Bookings.Domain;
using Najm.Modules.Catalog.Contracts;
using Najm.Modules.Coverage.Contracts;
using Najm.Modules.Customers.Contracts;
using Najm.Modules.Employees.Contracts;
using Najm.Modules.Promotions.Contracts;
using Najm.Modules.Scheduling.Contracts;

namespace Najm.Modules.Bookings.Application;

/// <param name="AddressId">A saved address of the customer; otherwise <paramref name="Latitude"/>/<paramref name="Longitude"/> (map pin or GPS).</param>
/// <param name="Notes">Extra directions for a map pin (building, gate, parking).</param>
public sealed record BookingLocationInput(Guid? AddressId, double? Latitude, double? Longitude, string? Notes);

public sealed record BookingItemInput(Guid VehicleId, Guid PackageId, IReadOnlyList<Guid>? ExtraIds, DateTimeOffset StartsAt);

public sealed record CreateBookingsCommand(
    Guid CustomerId,
    BookingLocationInput Location,
    IReadOnlyList<BookingItemInput> Items,
    string? Notes,
    string? IdempotencyKey,
    BookingActor Actor,
    string? CouponCode = null);

public sealed record QuoteItemInput(Guid VehicleId, Guid PackageId, IReadOnlyList<Guid>? ExtraIds);

/// <summary>Price of one vehicle's service, with its share of the discount.</summary>
public sealed record PriceQuoteItem(Guid VehicleId, ServiceQuote Quote, decimal Subtotal, decimal Discount, decimal Total);

public sealed record PriceQuote(IReadOnlyList<PriceQuoteItem> Items, decimal Subtotal, decimal Discount, decimal Total, string? CouponCode);

/// <param name="Replayed">True when the idempotency key matched an earlier request (nothing new was booked).</param>
public sealed record BookingGroupResult(Guid GroupId, IReadOnlyList<Booking> Bookings, bool Replayed);

/// <summary>How a change is made: customers are held to the self-service cutoff and the public booking rules.</summary>
public enum ChangeMode
{
    Customer,
    Admin,
}

/// <summary>
/// Creating, cancelling, rescheduling and (re)assigning bookings. Every capacity change runs in one transaction
/// under the Scheduling reservation lock, so a booking and its reservation always change together.
/// </summary>
public sealed class BookingService(
    NajmDbContext db,
    ICustomerAssets customers,
    ICoverageService coverage,
    IServiceQuoter quoter,
    IScheduler scheduler,
    ISchedulingPolicy policy,
    IEmployeeDirectory employees,
    ICoupons coupons,
    BookingNotifications notifications,
    TimeProvider clock)
{
    private const int MaxNotesLength = 500;
    private const int MaxReasonLength = 300;

    public async Task<Result<BookingGroupResult>> CreateAsync(CreateBookingsCommand command, CancellationToken ct)
    {
        var items = command.Items ?? [];
        if (items.Count is 0 or > BookingErrors.MaxItems || items.Select(i => i.VehicleId).Distinct().Count() != items.Count)
        {
            return BookingErrors.ItemsInvalid;
        }

        var notes = TextNormalization.TrimToNull(command.Notes);
        if (notes?.Length > MaxNotesLength || TextNormalization.TrimToNull(command.Location.Notes)?.Length > MaxNotesLength)
        {
            return BookingErrors.NotesTooLong;
        }

        var idempotencyKey = command.IdempotencyKey?.Trim();
        if (idempotencyKey is not null && idempotencyKey.Length is 0 or > 100)
        {
            return BookingErrors.IdempotencyKeyInvalid;
        }

        // Fast path for a retried request (checked again under the lock below).
        if (idempotencyKey is not null && await FindGroupAsync(command.CustomerId, idempotencyKey, ct) is { } earlier)
        {
            return earlier;
        }

        var vehicles = await customers.GetVehiclesAsync(command.CustomerId, items.Select(i => i.VehicleId).ToList(), ct);
        if (vehicles.Count != items.Count)
        {
            return BookingErrors.VehicleNotFound;
        }

        var location = await ResolveLocationAsync(command.CustomerId, command.Location, ct);
        if (!location.IsSuccess)
        {
            return location.Error;
        }

        var (latitude, longitude, snapshot) = location.Value;
        var area = await coverage.FindAreaAsync(latitude, longitude, ct);
        if (area is null)
        {
            return BookingErrors.LocationNotCovered;
        }

        var planned = new List<(BookingItemInput Item, CustomerVehicleInfo Vehicle, ServiceQuote Quote)>();
        foreach (var item in items)
        {
            var vehicle = vehicles.Single(v => v.Id == item.VehicleId);
            var quote = await quoter.QuoteAsync(vehicle.VehicleCategoryId, item.PackageId, item.ExtraIds ?? [], ct);
            if (!quote.IsSuccess)
            {
                return quote.Error;
            }

            planned.Add((item, vehicle, quote.Value));
        }

        var now = clock.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await scheduler.AcquireLockAsync(ct);

        if (idempotencyKey is not null && await FindGroupAsync(command.CustomerId, idempotencyKey, ct) is { } concurrent)
        {
            return concurrent;
        }

        var group = BookingGroup.Create(command.CustomerId, idempotencyKey, now);
        var shares = new decimal[planned.Count];
        CouponQuote? coupon = null;
        if (TextNormalization.TrimToNull(command.CouponCode) is { } code)
        {
            // Under the booking lock, so coupon usage limits cannot be exceeded by parallel checkouts.
            var couponResult = await QuoteCouponAsync(code, command.CustomerId, planned.Select(p => p.Quote.TotalPrice).ToList(), ct);
            if (!couponResult.IsSuccess)
            {
                await transaction.RollbackAsync(ct);
                return couponResult.Error;
            }

            (coupon, shares) = couponResult.Value;
            coupons.Redeem(coupon, command.CustomerId, group.Id);
        }

        db.Add(group);
        var bookings = new List<Booking>();
        for (var index = 0; index < planned.Count; index++)
        {
            var (item, vehicle, quote) = planned[index];
            var bookingId = Guid.CreateVersion7(now);
            var reservation = await scheduler.ReserveAsync(
                new ReservationRequest(item.StartsAt, quote.TotalDurationMinutes, latitude, longitude, bookingId), ct);
            if (!reservation.IsSuccess)
            {
                await transaction.RollbackAsync(ct);
                return planned.Count == 1 || reservation.Error.Code != "scheduling.slot_unavailable"
                    ? MapSchedulingError(reservation.Error)
                    : BookingErrors.ItemUnavailable(index, vehicle.PlateNumber);
            }

            var booking = Booking.Create(
                bookingId,
                group.Id,
                command.CustomerId,
                new VehicleSnapshot(
                    vehicle.Id, vehicle.VehicleCategoryId, vehicle.PlateNumber, vehicle.Year,
                    vehicle.Category, vehicle.Make, vehicle.Model, vehicle.Color, vehicle.MakeId),
                (area.ServiceAreaId, area.Name),
                latitude,
                longitude,
                snapshot,
                item.PackageId,
                quote.Lines.Select(l => new BookingLine(
                    l.Kind == QuoteLineKind.Package ? BookingLineKind.Package : BookingLineKind.Extra,
                    l.ItemId, l.Name, l.Price, l.DurationMinutes)).ToList(),
                reservation.Value.Time,
                reservation.Value.EmployeeId,
                reservation.Value.ReservationId,
                notes,
                command.Actor,
                now,
                shares[index],
                coupon?.Code);
            db.Add(booking);
            bookings.Add(booking);
        }

        await notifications.CollectAsync(ct);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return new BookingGroupResult(group.Id, bookings, Replayed: false);
    }

    public async Task<Result<Booking>> CancelAsync(Guid bookingId, Guid? customerId, ChangeMode mode, BookingActor actor, string? reason, CancellationToken ct)
    {
        var cleaned = TextNormalization.TrimToNull(reason);
        if (cleaned?.Length > MaxReasonLength)
        {
            return BookingErrors.ReasonTooLong;
        }

        // Admins may also cancel a visit that is under way (until the service starts), e.g. when the customer calls.
        return await ChangeAsync(bookingId, customerId, mode, async (booking, now) =>
        {
            if (booking.ReservationId is { } reservationId)
            {
                await scheduler.ReleaseAsync(reservationId, ct);
            }

            booking.Cancel(actor, cleaned, now);

            // The coupon use comes back once every booking of the checkout is cancelled.
            if (booking.CouponCode is not null
                && !await db.Set<Booking>().AnyAsync(b => b.GroupId == booking.GroupId && b.Id != booking.Id && b.Status != BookingStatus.Cancelled, ct))
            {
                await coupons.ReleaseAsync(booking.GroupId, ct);
            }

            return Result.Success();
        }, ct, allowVisitInProgress: true);
    }

    /// <summary>
    /// Moves the booking: releases the old capacity and reserves the new slot atomically (all or nothing).
    /// Admins may pick times outside the public booking rules; employee shifts, overlaps and travel still apply.
    /// </summary>
    public async Task<Result<Booking>> RescheduleAsync(
        Guid bookingId, Guid? customerId, ChangeMode mode, DateTimeOffset startsAt, BookingActor actor, string? reason, CancellationToken ct)
    {
        var cleaned = TextNormalization.TrimToNull(reason);
        if (cleaned?.Length > MaxReasonLength)
        {
            return BookingErrors.ReasonTooLong;
        }

        return await ChangeAsync(bookingId, customerId, mode, async (booking, now) =>
        {
            if (startsAt.ToUniversalTime() == booking.StartsAt)
            {
                return Result.Success();
            }

            if (booking.ReservationId is { } old)
            {
                await scheduler.ReleaseAsync(old, ct);
            }

            var reservation = await scheduler.ReserveAsync(
                new ReservationRequest(
                    startsAt, booking.DurationMinutes, booking.Latitude, booking.Longitude, booking.Id,
                    BypassBookingWindow: mode == ChangeMode.Admin),
                ct);
            if (!reservation.IsSuccess)
            {
                return MapSchedulingError(reservation.Error);
            }

            booking.Reschedule(reservation.Value.Time, reservation.Value.EmployeeId, reservation.Value.ReservationId, actor, cleaned, now);
            return Result.Success();
        }, ct);
    }

    /// <summary>Admin (re)assignment: to <paramref name="employeeId"/>, or automatically when null. Clears an attention flag.</summary>
    public async Task<Result<Booking>> AssignAsync(Guid bookingId, Guid? employeeId, BookingActor actor, string? reason, CancellationToken ct)
    {
        var cleaned = TextNormalization.TrimToNull(reason);
        if (cleaned?.Length > MaxReasonLength)
        {
            return BookingErrors.ReasonTooLong;
        }

        if (employeeId is { } id && (await employees.GetAsync([id], ct)).GetValueOrDefault(id) is not { IsActive: true })
        {
            return BookingErrors.EmployeeNotFound;
        }

        return await ChangeAsync(bookingId, null, ChangeMode.Admin, async (booking, now) =>
        {
            // Release first so the current employee can be chosen again (e.g. to clear a flag once their shift is back).
            if (booking.ReservationId is { } old)
            {
                await scheduler.ReleaseAsync(old, ct);
            }

            var reservation = await scheduler.ReserveAsync(
                new ReservationRequest(
                    booking.StartsAt, booking.DurationMinutes, booking.Latitude, booking.Longitude, booking.Id,
                    EmployeeId: employeeId, BypassBookingWindow: true),
                ct);
            if (!reservation.IsSuccess)
            {
                return employeeId is null ? MapSchedulingError(reservation.Error) : BookingErrors.EmployeeCannotTake;
            }

            booking.Reassign(reservation.Value.EmployeeId, reservation.Value.ReservationId, actor, cleaned, now);
            return Result.Success();
        }, ct);
    }

    /// <summary>Latest moment a customer may still cancel or reschedule in the app.</summary>
    public async Task<TimeSpan> CustomerCutoffAsync(CancellationToken ct) => await policy.CustomerChangeCutoffAsync(ct);

    public static bool CustomerCanChange(Booking booking, TimeSpan cutoff, DateTimeOffset now) =>
        booking.Status == BookingStatus.Confirmed && booking.StartsAt - now > cutoff;

    private async Task<Result<Booking>> ChangeAsync(
        Guid bookingId,
        Guid? customerId,
        ChangeMode mode,
        Func<Booking, DateTimeOffset, Task<Result>> change,
        CancellationToken ct,
        bool allowVisitInProgress = false)
    {
        var now = clock.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await scheduler.AcquireLockAsync(ct);

        var booking = await db.Set<Booking>()
            .Include(b => b.StatusHistory)
            .Include(b => b.AssignmentHistory)
            .SingleOrDefaultAsync(b => b.Id == bookingId && (customerId == null || b.CustomerId == customerId), ct);
        if (booking is null)
        {
            return BookingErrors.NotFound;
        }

        if (mode == ChangeMode.Customer)
        {
            if (booking.Status != BookingStatus.Confirmed)
            {
                return BookingErrors.NotChangeable;
            }

            var cutoff = await policy.CustomerChangeCutoffAsync(ct);
            if (!CustomerCanChange(booking, cutoff, now))
            {
                return BookingErrors.ChangeWindowClosed(cutoff);
            }
        }
        else if (booking.Status != BookingStatus.Confirmed
                 && !(allowVisitInProgress && booking.Status is BookingStatus.OnTheWay or BookingStatus.Arrived))
        {
            // Once the employee is on the way, the visit follows the service workflow.
            return BookingErrors.NotChangeable;
        }

        var result = await change(booking, now);
        if (!result.IsSuccess)
        {
            await transaction.RollbackAsync(ct);
            return result.Error;
        }

        try
        {
            await notifications.CollectAsync(ct);
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return BookingErrors.ConcurrentChange;
        }

        return booking;
    }

    /// <summary>
    /// Prices a checkout without booking: current catalog prices per vehicle and, with a coupon, the discount the
    /// coupon would give now (it is checked again when booking).
    /// </summary>
    public async Task<Result<PriceQuote>> QuoteAsync(Guid customerId, IReadOnlyList<QuoteItemInput> items, string? couponCode, CancellationToken ct)
    {
        items ??= [];
        if (items.Count is 0 or > BookingErrors.MaxItems || items.Select(i => i.VehicleId).Distinct().Count() != items.Count)
        {
            return BookingErrors.ItemsInvalid;
        }

        var vehicles = await customers.GetVehiclesAsync(customerId, items.Select(i => i.VehicleId).ToList(), ct);
        if (vehicles.Count != items.Count)
        {
            return BookingErrors.VehicleNotFound;
        }

        var quotes = new List<ServiceQuote>();
        foreach (var item in items)
        {
            var quote = await quoter.QuoteAsync(vehicles.Single(v => v.Id == item.VehicleId).VehicleCategoryId, item.PackageId, item.ExtraIds ?? [], ct);
            if (!quote.IsSuccess)
            {
                return quote.Error;
            }

            quotes.Add(quote.Value);
        }

        var shares = new decimal[quotes.Count];
        string? code = null;
        if (TextNormalization.TrimToNull(couponCode) is { } requested)
        {
            var couponResult = await QuoteCouponAsync(requested, customerId, quotes.Select(q => q.TotalPrice).ToList(), ct);
            if (!couponResult.IsSuccess)
            {
                return couponResult.Error;
            }

            (var coupon, shares) = couponResult.Value;
            code = coupon.Code;
        }

        var lines = items.Select((item, i) => new PriceQuoteItem(
            item.VehicleId, quotes[i], quotes[i].TotalPrice, shares[i], quotes[i].TotalPrice - shares[i])).ToList();
        return new PriceQuote(lines, lines.Sum(l => l.Subtotal), lines.Sum(l => l.Discount), lines.Sum(l => l.Total), code);
    }

    private async Task<Result<(CouponQuote Coupon, decimal[] Shares)>> QuoteCouponAsync(
        string code, Guid customerId, IReadOnlyList<decimal> subtotals, CancellationToken ct)
    {
        var isFirstBooking = !await db.Set<Booking>().AnyAsync(b => b.CustomerId == customerId && b.Status != BookingStatus.Cancelled, ct);
        var result = await coupons.QuoteAsync(code, customerId, subtotals.Sum(), isFirstBooking, ct);
        return result.IsSuccess ? (result.Value, SplitDiscount(result.Value.Discount, subtotals)) : result.Error;
    }

    /// <summary>
    /// Splits an order discount across its bookings in proportion to their subtotals, in fils (0.001 JOD); the last
    /// booking takes the rounding remainder so the shares add up exactly.
    /// </summary>
    public static decimal[] SplitDiscount(decimal discount, IReadOnlyList<decimal> subtotals)
    {
        var total = subtotals.Sum();
        var shares = new decimal[subtotals.Count];
        if (discount <= 0 || total <= 0)
        {
            return shares;
        }

        var remaining = discount;
        for (var i = 0; i < subtotals.Count; i++)
        {
            shares[i] = i == subtotals.Count - 1
                ? remaining
                : Math.Min(Math.Round(discount * subtotals[i] / total, 3, MidpointRounding.ToZero), subtotals[i]);
            remaining -= shares[i];
        }

        return shares;
    }

    private async Task<BookingGroupResult?> FindGroupAsync(Guid customerId, string idempotencyKey, CancellationToken ct)
    {
        var group = await db.Set<BookingGroup>().AsNoTracking()
            .SingleOrDefaultAsync(g => g.CustomerId == customerId && g.IdempotencyKey == idempotencyKey, ct);
        if (group is null)
        {
            return null;
        }

        var bookings = await db.Set<Booking>().AsNoTracking().Where(b => b.GroupId == group.Id).OrderBy(b => b.StartsAt).ToListAsync(ct);
        return new BookingGroupResult(group.Id, bookings, Replayed: true);
    }

    private async Task<Result<(double Latitude, double Longitude, LocationSnapshot Snapshot)>> ResolveLocationAsync(
        Guid customerId, BookingLocationInput input, CancellationToken ct)
    {
        var notes = TextNormalization.TrimToNull(input.Notes);
        if (input.AddressId is { } addressId)
        {
            var a = await customers.GetAddressAsync(customerId, addressId, ct);
            return a is null
                ? BookingErrors.AddressNotFound
                : (a.Latitude, a.Longitude, new LocationSnapshot(
                    a.Id, a.Label, a.Street, a.BuildingNumber, a.Floor, a.Apartment, a.Landmark,
                    a.AccessInstructions, a.GateCode, a.ParkingDetails, notes));
        }

        if (input.Latitude is not { } lat || input.Longitude is not { } lng || lat is < -90 or > 90 || lng is < -180 or > 180)
        {
            return BookingErrors.LocationRequired;
        }

        return (lat, lng, new LocationSnapshot(null, null, null, null, null, null, null, null, null, null, notes));
    }

    private static Error MapSchedulingError(Error error) => error.Code switch
    {
        "scheduling.slot_unavailable" => BookingErrors.SlotUnavailable,
        "scheduling.location_not_covered" => BookingErrors.LocationNotCovered,
        _ => error,
    };
}

