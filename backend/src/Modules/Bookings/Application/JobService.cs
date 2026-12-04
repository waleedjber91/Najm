using Microsoft.EntityFrameworkCore;
using Najm.BuildingBlocks.Domain;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.BuildingBlocks.Infrastructure.Storage;
using Najm.BuildingBlocks.Infrastructure.Time;
using Najm.Modules.Bookings.Domain;
using Najm.Modules.Employees.Contracts;

namespace Najm.Modules.Bookings.Application;

/// <summary>A location reading from the employee's phone.</summary>
public sealed record GpsFix(double? Latitude, double? Longitude, double? AccuracyMeters);

public sealed record PhotoUpload(PhotoKind Kind, Stream Content, DateTimeOffset? CapturedAt, GpsFix Location);

/// <summary>
/// The assigned employee's on-site workflow: On the way → Arrived (GPS-checked) → Service started (before photos)
/// → Completed (after photos). Payment is recorded separately (Payments module) at any point of the visit.
/// </summary>
public sealed class JobService(
    NajmDbContext db,
    IEmployeeDirectory employees,
    ServiceSettingsService serviceSettings,
    IFileStorage storage,
    BusinessTime time,
    BookingNotifications notifications,
    TimeProvider clock)
{
    private const int MaxReasonLength = 300;

    private static readonly BookingStatus[] InProgress = [BookingStatus.OnTheWay, BookingStatus.Arrived, BookingStatus.ServiceStarted];

    /// <summary>The active employee record behind a signed-in Employee-app user.</summary>
    public async Task<Result<EmployeeInfo>> ResolveEmployeeAsync(Guid userId, CancellationToken ct) =>
        await employees.FindByUserAsync(userId, ct) is { IsActive: true } employee ? employee : JobErrors.NotAnEmployee;

    public Task<Result<Booking>> StartTripAsync(Guid userId, Guid bookingId, CancellationToken ct) =>
        StepAsync(userId, bookingId, async (booking, employee, settings, now) =>
        {
            if (booking.Status != BookingStatus.Confirmed)
            {
                return JobErrors.StepNotAllowed;
            }

            var earliest = booking.StartsAt.AddMinutes(-settings.OnTheWayLeadMinutes);
            if (now < earliest)
            {
                return JobErrors.TooEarly(time.ToLocal(earliest).ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture));
            }

            var busy = await db.Set<Booking>().AnyAsync(
                b => b.EmployeeId == employee.Id && b.Id != booking.Id && InProgress.Contains(b.Status), ct);
            if (busy)
            {
                return JobErrors.AnotherJobActive;
            }

            booking.StartTrip(BookingActor.Employee(userId), now);
            return Result.Success();
        }, ct);

    /// <summary>Arrival needs a GPS fix within the configured accuracy and radius of the booking pin.</summary>
    public Task<Result<Booking>> ArriveAsync(Guid userId, Guid bookingId, GpsFix fix, CancellationToken ct) =>
        StepAsync(userId, bookingId, (booking, _, settings, now) =>
        {
            if (booking.Status != BookingStatus.OnTheWay)
            {
                return Task.FromResult(Result.Failure(JobErrors.StepNotAllowed));
            }

            if (fix is not { Latitude: { } lat, Longitude: { } lng, AccuracyMeters: { } accuracy } || !GeoMath.IsValid(lat, lng)
                || !double.IsFinite(accuracy) || accuracy < 0)
            {
                return Task.FromResult(Result.Failure(JobErrors.LocationRequired));
            }

            if (accuracy > settings.MaxGpsAccuracyMeters)
            {
                return Task.FromResult(Result.Failure(JobErrors.GpsInaccurate(accuracy, settings.MaxGpsAccuracyMeters)));
            }

            var distance = GeoMath.DistanceMeters(lat, lng, booking.Latitude, booking.Longitude);
            if (distance > settings.ArrivalRadiusMeters)
            {
                return Task.FromResult(Result.Failure(JobErrors.TooFar(distance, settings.ArrivalRadiusMeters)));
            }

            booking.Arrive(new ArrivalCheck(lat, lng, accuracy, Math.Round(distance, 1), false, null), BookingActor.Employee(userId), now);
            return Task.FromResult(Result.Success());
        }, ct);

    public Task<Result<Booking>> StartServiceAsync(Guid userId, Guid bookingId, CancellationToken ct) =>
        StepAsync(userId, bookingId, async (booking, _, settings, now) =>
        {
            if (booking.Status != BookingStatus.Arrived)
            {
                return JobErrors.StepNotAllowed;
            }

            var taken = await CountPhotosAsync(booking.Id, PhotoKind.Before, ct);
            if (taken < settings.MinBeforePhotos)
            {
                return JobErrors.PhotosMissing(PhotoKind.Before, settings.MinBeforePhotos, taken);
            }

            booking.StartService(BookingActor.Employee(userId), now);
            return Result.Success();
        }, ct);

    public Task<Result<Booking>> CompleteAsync(Guid userId, Guid bookingId, CancellationToken ct) =>
        StepAsync(userId, bookingId, async (booking, _, settings, now) =>
        {
            if (booking.Status != BookingStatus.ServiceStarted)
            {
                return JobErrors.StepNotAllowed;
            }

            var taken = await CountPhotosAsync(booking.Id, PhotoKind.After, ct);
            if (taken < settings.MinAfterPhotos)
            {
                return JobErrors.PhotosMissing(PhotoKind.After, settings.MinAfterPhotos, taken);
            }

            booking.Complete(BookingActor.Employee(userId), now);
            return Result.Success();
        }, ct);

    /// <summary>On site, but the customer or vehicle could not be reached.</summary>
    public Task<Result<Booking>> CustomerUnavailableAsync(Guid userId, Guid bookingId, string? reason, CancellationToken ct)
    {
        var cleaned = TextNormalization.TrimToNull(reason);
        if (cleaned is null || cleaned.Length > MaxReasonLength)
        {
            return Task.FromResult<Result<Booking>>(JobErrors.ReasonRequired);
        }

        return StepAsync(userId, bookingId, (booking, _, _, now) =>
        {
            if (booking.Status != BookingStatus.Arrived)
            {
                return Task.FromResult(Result.Failure(JobErrors.StepNotAllowed));
            }

            booking.MarkCustomerUnavailable(BookingActor.Employee(userId), cleaned, now);
            return Task.FromResult(Result.Success());
        }, ct);
    }

    /// <summary>
    /// Stores a before/after photo. Before photos are taken once arrived (until the service starts); after photos while
    /// the service is in progress. The file type is checked from its content.
    /// </summary>
    public async Task<Result<BookingPhoto>> AddPhotoAsync(Guid userId, Guid bookingId, PhotoUpload upload, CancellationToken ct)
    {
        var employeeResult = await ResolveEmployeeAsync(userId, ct);
        if (!employeeResult.IsSuccess)
        {
            return employeeResult.Error;
        }

        var employee = employeeResult.Value;
        var booking = await db.Set<Booking>().AsNoTracking().SingleOrDefaultAsync(b => b.Id == bookingId && b.EmployeeId == employee.Id, ct);
        if (booking is null)
        {
            return BookingErrors.NotFound;
        }

        var openStatus = upload.Kind == PhotoKind.Before ? BookingStatus.Arrived : BookingStatus.ServiceStarted;
        if (booking.Status != openStatus)
        {
            return JobErrors.PhotoStageClosed;
        }

        var settings = await serviceSettings.GetAsync(ct);
        if (await CountPhotosAsync(booking.Id, upload.Kind, ct) >= settings.MaxPhotosPerKind)
        {
            return JobErrors.PhotoLimit(settings.MaxPhotosPerKind);
        }

        var maxBytes = settings.MaxPhotoSizeMb * 1024L * 1024L;
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await upload.Content.ReadAsync(chunk, ct)) > 0)
        {
            if (buffer.Length + read > maxBytes)
            {
                return JobErrors.PhotoTooLarge(settings.MaxPhotoSizeMb);
            }

            buffer.Write(chunk, 0, read);
        }

        if (ImageSniffer.Detect(buffer.GetBuffer().AsSpan(0, (int)Math.Min(buffer.Length, 32))) is not { } type)
        {
            return JobErrors.PhotoInvalid;
        }

        var fix = upload.Location;
        var hasLocation = fix is { Latitude: { } lat, Longitude: { } lng } && GeoMath.IsValid(lat, lng);
        var now = clock.GetUtcNow();
        var photoId = Guid.CreateVersion7(now);
        var key = $"bookings/{booking.Id:N}/{photoId:N}.{type.Extension}";

        buffer.Position = 0;
        await storage.SaveAsync(key, buffer, ct);

        var photo = BookingPhoto.Create(
            photoId,
            booking.Id,
            upload.Kind,
            employee.Id,
            userId,
            key,
            type.ContentType,
            buffer.Length,
            upload.CapturedAt?.ToUniversalTime() ?? now,
            hasLocation ? fix.Latitude : null,
            hasLocation ? fix.Longitude : null,
            hasLocation && fix.AccuracyMeters is { } accuracy && double.IsFinite(accuracy) && accuracy >= 0 ? accuracy : null,
            now);
        db.Add(photo);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch
        {
            await storage.DeleteAsync(key, CancellationToken.None);
            throw;
        }

        return photo;
    }

    /// <summary>Deletes a mistaken photo while its stage is still open.</summary>
    public async Task<Result> DeletePhotoAsync(Guid userId, Guid bookingId, Guid photoId, CancellationToken ct)
    {
        var employeeResult = await ResolveEmployeeAsync(userId, ct);
        if (!employeeResult.IsSuccess)
        {
            return employeeResult.Error;
        }

        var booking = await db.Set<Booking>().AsNoTracking()
            .SingleOrDefaultAsync(b => b.Id == bookingId && b.EmployeeId == employeeResult.Value.Id, ct);
        if (booking is null)
        {
            return BookingErrors.NotFound;
        }

        var photo = await db.Set<BookingPhoto>().SingleOrDefaultAsync(p => p.Id == photoId && p.BookingId == bookingId, ct);
        if (photo is null)
        {
            return JobErrors.PhotoNotFound;
        }

        var openStatus = photo.Kind == PhotoKind.Before ? BookingStatus.Arrived : BookingStatus.ServiceStarted;
        if (booking.Status != openStatus)
        {
            return JobErrors.PhotoStageClosed;
        }

        db.Remove(photo);
        await db.SaveChangesAsync(ct);
        await storage.DeleteAsync(photo.StorageKey, ct);
        return Result.Success();
    }

    /// <summary>
    /// Admin confirms the arrival when GPS validation is impossible (no signal, poor accuracy). The reason is recorded
    /// in the arrival check and in the status history.
    /// </summary>
    public async Task<Result<Booking>> OverrideArrivalAsync(Guid adminUserId, Guid bookingId, string? reason, CancellationToken ct)
    {
        var cleaned = TextNormalization.TrimToNull(reason);
        if (cleaned is null || cleaned.Length > MaxReasonLength)
        {
            return JobErrors.ReasonRequired;
        }

        var booking = await db.Set<Booking>().SingleOrDefaultAsync(b => b.Id == bookingId, ct);
        if (booking is null)
        {
            return BookingErrors.NotFound;
        }

        if (booking.Status is not (BookingStatus.Confirmed or BookingStatus.OnTheWay) || booking.NeedsAttention)
        {
            return JobErrors.StepNotAllowed;
        }

        booking.Arrive(new ArrivalCheck(null, null, null, null, true, cleaned), BookingActor.Admin(adminUserId), clock.GetUtcNow());
        return await SaveAsync(booking, ct);
    }

    public Task<int> CountPhotosAsync(Guid bookingId, PhotoKind kind, CancellationToken ct) =>
        db.Set<BookingPhoto>().CountAsync(p => p.BookingId == bookingId && p.Kind == kind, ct);

    private async Task<Result<Booking>> StepAsync(
        Guid userId,
        Guid bookingId,
        Func<Booking, EmployeeInfo, ServiceSettings, DateTimeOffset, Task<Result>> step,
        CancellationToken ct)
    {
        var employeeResult = await ResolveEmployeeAsync(userId, ct);
        if (!employeeResult.IsSuccess)
        {
            return employeeResult.Error;
        }

        var employee = employeeResult.Value;
        var booking = await db.Set<Booking>().SingleOrDefaultAsync(b => b.Id == bookingId && b.EmployeeId == employee.Id, ct);
        if (booking is null)
        {
            return BookingErrors.NotFound;
        }

        if (booking.NeedsAttention)
        {
            return JobErrors.NeedsAttention;
        }

        var settings = await serviceSettings.GetAsync(ct);
        var result = await step(booking, employee, settings, clock.GetUtcNow());
        return result.IsSuccess ? await SaveAsync(booking, ct) : result.Error;
    }

    private async Task<Result<Booking>> SaveAsync(Booking booking, CancellationToken ct)
    {
        try
        {
            await notifications.CollectAsync(ct);
            await db.SaveChangesAsync(ct);
            return booking;
        }
        catch (DbUpdateConcurrencyException)
        {
            return BookingErrors.ConcurrentChange;
        }
    }
}
