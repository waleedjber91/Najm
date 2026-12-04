using Najm.BuildingBlocks.Domain;
using Najm.Modules.Bookings.Application;
using Najm.Modules.Communications.Application;
using Najm.Modules.Communications.Contracts;
using Najm.Modules.Communications.Domain;
using Najm.Modules.Promotions.Domain;

namespace Najm.UnitTests.Engagement;

public sealed class EngagementRulesTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 4, 10, 0, 0, TimeSpan.Zero);

    private static Coupon NewCoupon(DiscountType type, decimal value, decimal? max = null) =>
        Coupon.Create("TEST", new CouponValues(null, type, value, max, null, null, null, null, null, false, true), Now);

    [Theory]
    [InlineData("10", null, "7.5", "0.75")]
    [InlineData("10", "0.5", "7.5", "0.5")]
    [InlineData("33", null, "10", "3.3")]
    [InlineData("100", null, "7.5", "7.5")]
    [InlineData("12.5", null, "7.777", "0.972")]
    public void Percentage_discounts_round_to_fils_and_respect_the_cap(string percent, string? cap, string subtotal, string expected)
    {
        static decimal D(string s) => decimal.Parse(s, System.Globalization.CultureInfo.InvariantCulture);
        var coupon = NewCoupon(DiscountType.Percentage, D(percent), cap is null ? null : D(cap));
        Assert.Equal(D(expected), coupon.DiscountFor(D(subtotal)));
    }

    [Fact]
    public void Fixed_discounts_never_exceed_the_subtotal()
    {
        Assert.Equal(2m, NewCoupon(DiscountType.FixedAmount, 2).DiscountFor(7.5m));
        Assert.Equal(1.5m, NewCoupon(DiscountType.FixedAmount, 2).DiscountFor(1.5m));
    }

    [Theory]
    [InlineData(" summer-25 ", "SUMMER-25")]
    [InlineData("AB", null)]
    [InlineData("WITH SPACE", null)]
    [InlineData("خصم10", null)]
    [InlineData("ABCDEFGHIJKLMNOPQRSTU", null)]
    public void Codes_are_normalized_and_checked(string input, string? expected) =>
        Assert.Equal(expected, Coupon.NormalizeCode(input));

    [Fact]
    public void Coupon_values_are_validated()
    {
        CouponValues Values(DiscountType type, decimal value, DateTimeOffset? from = null, DateTimeOffset? to = null, int? max = null) =>
            new(null, type, value, null, null, from, to, max, null, false, true);

        Assert.True(Coupon.IsValid(Values(DiscountType.Percentage, 100)));
        Assert.False(Coupon.IsValid(Values(DiscountType.Percentage, 101)));
        Assert.False(Coupon.IsValid(Values(DiscountType.FixedAmount, 0)));
        Assert.False(Coupon.IsValid(Values(DiscountType.FixedAmount, 1.2345m)));
        Assert.False(Coupon.IsValid(Values(DiscountType.FixedAmount, 1, Now, Now)));
        Assert.False(Coupon.IsValid(Values(DiscountType.FixedAmount, 1, max: 0)));
    }

    [Fact]
    public void An_order_discount_is_split_by_subtotal_and_adds_up_exactly()
    {
        var shares = BookingService.SplitDiscount(1m, [7.5m, 7.5m, 7.5m]);
        Assert.Equal([0.333m, 0.333m, 0.334m], shares);
        Assert.Equal(1m, shares.Sum());

        Assert.Equal([0.75m, 2.25m], BookingService.SplitDiscount(3m, [2.5m, 7.5m]));
        Assert.Equal([0m, 0m], BookingService.SplitDiscount(0m, [2.5m, 7.5m]));
    }

    [Fact]
    public void Templates_fill_placeholders_in_both_languages()
    {
        var text = NotificationTemplate.Render(
            new LocalizedText("{employee} is on the way ({reference})", "{employee} في الطريق ({reference})"),
            new Dictionary<string, LocalizedText>
            {
                ["employee"] = new("Ali", "علي"),
                ["reference"] = new("K7M2Q9XA", "K7M2Q9XA"),
            });
        Assert.Equal("Ali is on the way (K7M2Q9XA)", text.En);
        Assert.Equal("علي في الطريق (K7M2Q9XA)", text.Ar);
        Assert.Equal("{missing}", NotificationTemplate.Render("{missing}", new Dictionary<string, string>()));
        Assert.Equal(["a", "b_c"], NotificationTemplate.PlaceholdersIn("{a} and {b_c}"));
    }

    [Fact]
    public void Every_event_template_uses_only_its_own_placeholders()
    {
        Assert.Equal(NotificationEvents.All.Count, NotificationEvents.All.Select(e => e.Key).Distinct().Count());
        foreach (var e in NotificationEvents.All)
        {
            var used = new[] { e.Title.En, e.Title.Ar, e.Body.En, e.Body.Ar }.SelectMany(NotificationTemplate.PlaceholdersIn);
            Assert.All(used, p => Assert.Contains(p, e.Placeholders));
        }
    }

    [Fact]
    public void Deliveries_retry_with_backoff_then_fail()
    {
        var notification = Notification.Create(
            new NotificationRequest(Guid.NewGuid(), NotificationAudience.Customer, NotificationEvents.BookingConfirmed, new Dictionary<string, LocalizedText>()),
            Now);
        var delivery = NotificationDelivery.Create(notification, NotificationChannel.WhatsApp, "ar", Now);

        delivery.Fail("timeout", permanent: false, null, Now);
        Assert.Equal(DeliveryStatus.Pending, delivery.Status);
        Assert.Equal(Now.AddMinutes(1), delivery.NextAttemptAt);
        delivery.Fail("timeout", permanent: false, null, Now);
        Assert.Equal(Now.AddMinutes(5), delivery.NextAttemptAt);
        for (var i = 0; i < 3; i++)
        {
            delivery.Fail("timeout", permanent: false, null, Now);
        }

        Assert.Equal(DeliveryStatus.Failed, delivery.Status);
        Assert.Equal(NotificationDelivery.MaxAttempts, delivery.Attempts);

        var permanent = NotificationDelivery.Create(notification, NotificationChannel.Sms, "en", Now);
        permanent.Fail("invalid number", permanent: true, null, Now);
        Assert.Equal(DeliveryStatus.Failed, permanent.Status);
    }

    [Fact]
    public void Reminder_offsets_skip_disabled_ones_largest_first()
    {
        var settings = NotificationSettings.CreateDefault(Now);
        Assert.Equal([1440, 120], settings.Offsets);
        settings.Update(0, 60, Now);
        Assert.Equal([60], settings.Offsets);
        Assert.False(NotificationSettings.IsValid(-1, 0));
        Assert.False(NotificationSettings.IsValid(0, NotificationSettings.MaxReminderMinutes + 1));
    }

    [Fact]
    public void Mobile_numbers_are_masked_in_the_delivery_log() =>
        Assert.Equal("+96279*****67", NotificationDispatcher.Mask("+962791234567"));
}
