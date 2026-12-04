using Najm.BuildingBlocks.Domain;
using Najm.BuildingBlocks.Infrastructure.Web;
using Najm.Modules.Administration.Application;
using Najm.Modules.Administration.Domain;
using Najm.Modules.Employees.Domain;

namespace Najm.UnitTests.Administration;

public sealed class AdminOperationsRulesTests
{
    private static readonly DateTimeOffset ShiftStart = new(2035, 3, 1, 7, 0, 0, TimeSpan.Zero);
    private static readonly EmployeeShift Shift =
        EmployeeShift.Create(Guid.NewGuid(), new TimeRange(ShiftStart, ShiftStart.AddHours(8)), null, ShiftStart.AddDays(-1));

    // ---------- CSV ----------

    [Fact]
    public void Csv_quotes_separators_and_neutralises_formulas()
    {
        var text = Csv.Write(["A", "B"], [["x,y", "say \"hi\""], ["=SUM(A1)", "-cmd"], [-0.75m, null]]);
        Assert.Equal("A,B\r\n\"x,y\",\"say \"\"hi\"\"\"\r\n'=SUM(A1),'-cmd\r\n-0.750,\r\n", text);
    }

    [Fact]
    public void Csv_formats_values_invariantly()
    {
        Assert.Equal("2035-03-01 10:05", Csv.Cell(new DateTimeOffset(2035, 3, 1, 10, 5, 0, TimeSpan.FromHours(3))));
        Assert.Equal("2035-03-01", Csv.Cell(new DateOnly(2035, 3, 1)));
        Assert.Equal("7.500", Csv.Cell(7.5m));
        Assert.Equal("4.67", Csv.Cell(4.666));
        Assert.Equal("yes", Csv.Cell(true));
        Assert.Equal("Present", Csv.Cell("Present"));
        Assert.Equal("\"line\nbreak\"", Csv.Cell("line\nbreak"));
    }

    // ---------- date ranges ----------

    [Fact]
    public void Date_ranges_default_to_one_day_and_are_capped()
    {
        var today = new DateOnly(2035, 3, 1);
        Assert.Equal(new DateRange(today, today), DateRange.Create(null, null, today).Value);
        Assert.Equal(new DateRange(today.AddDays(-3), today.AddDays(-3)), DateRange.Create(today.AddDays(-3), null, today).Value);
        Assert.Equal(DateRange.MaxDays, DateRange.Create(today, today.AddDays(DateRange.MaxDays - 1), today).Value.Days);
        Assert.False(DateRange.Create(today, today.AddDays(DateRange.MaxDays), today).IsSuccess);
        Assert.Equal("common.date_range_invalid", DateRange.Create(today, today.AddDays(-1), today).Error?.Code);
    }

    // ---------- attendance ----------

    private static AttendanceValues Values(AttendanceStatus status, int? startMinutes = null, int? endMinutes = null, string? notes = null) =>
        new(status, startMinutes is { } s ? ShiftStart.AddMinutes(s) : null, endMinutes is { } e ? ShiftStart.AddMinutes(e) : null, notes);

    [Fact]
    public void Attendance_before_the_shift_only_allows_an_excused_absence()
    {
        var before = ShiftStart.AddHours(-1);
        Assert.Equal("not_started", AttendanceRecord.Problem(Shift, Values(AttendanceStatus.Absent), before));
        Assert.Equal("not_started", AttendanceRecord.Problem(Shift, Values(AttendanceStatus.Present), before));
        Assert.Null(AttendanceRecord.Problem(Shift, Values(AttendanceStatus.Excused), before));
    }

    [Theory]
    [InlineData(AttendanceStatus.Present, 0, 480, null)]
    [InlineData(AttendanceStatus.Late, 25, null, null)]
    [InlineData(AttendanceStatus.Present, null, null, null)]
    [InlineData(AttendanceStatus.Absent, 0, null, "times_for_absence")]
    [InlineData(AttendanceStatus.Excused, null, 60, "times_for_absence")]
    [InlineData(AttendanceStatus.Present, 120, 60, "times_invalid")]
    [InlineData(AttendanceStatus.Present, -400, null, "times_invalid")]
    [InlineData(AttendanceStatus.Present, 0, 900, "times_invalid")]
    public void Attendance_times_must_fit_the_status_and_the_shift(AttendanceStatus status, int? start, int? end, string? problem)
    {
        var now = ShiftStart.AddHours(20);
        Assert.Equal(problem, AttendanceRecord.Problem(Shift, Values(status, start, end), now));
    }

    [Fact]
    public void Attendance_times_cannot_be_in_the_future_and_notes_are_limited()
    {
        Assert.Equal("times_invalid", AttendanceRecord.Problem(Shift, Values(AttendanceStatus.Present, 0, 300), ShiftStart.AddHours(2)));
        Assert.Equal("notes_invalid", AttendanceRecord.Problem(Shift, Values(AttendanceStatus.Absent, notes: new string('x', 501)), ShiftStart.AddHours(9)));
    }

    [Fact]
    public void Adjusting_attendance_counts_and_keeps_the_reason()
    {
        var admin = Guid.NewGuid();
        var record = AttendanceRecord.Create(Shift, Values(AttendanceStatus.Late, 30), admin, ShiftStart.AddHours(9));
        var other = Guid.NewGuid();
        record.Adjust(Values(AttendanceStatus.Present, 0), "Approved delay", other, ShiftStart.AddHours(10));
        Assert.Equal(AttendanceStatus.Present, record.Status);
        Assert.Equal(1, record.Adjustments);
        Assert.Equal("Approved delay", record.AdjustmentReason);
        Assert.Equal(admin, record.RecordedBy);
        Assert.Equal(other, record.UpdatedBy);
    }

    // ---------- audit ----------

    private sealed record Body(string? Code, string? RefreshToken, string? Reason, Inner? Address, string[]? Tags);

    private sealed record Inner(string? GateCode, string Street);

    [Fact]
    public void Audit_details_hide_secrets_and_find_the_reason()
    {
        var (details, reason) = AuditSanitizer.Sanitize(new Dictionary<string, object?>
        {
            ["id"] = Guid.Empty,
            ["body"] = new Body("TEN", "secret-token", "Customer asked", new Inner("4321", "Main"), ["a"]),
            ["password"] = "hunter2",
        });
        Assert.Equal("Customer asked", reason);
        Assert.Contains("\"code\":\"TEN\"", details, StringComparison.Ordinal);
        Assert.Contains("\"street\":\"Main\"", details, StringComparison.Ordinal);
        Assert.DoesNotContain("secret-token", details, StringComparison.Ordinal);
        Assert.DoesNotContain("4321", details, StringComparison.Ordinal);
        Assert.DoesNotContain("hunter2", details, StringComparison.Ordinal);
        Assert.Contains("\"refreshToken\":\"[redacted]\"", details, StringComparison.Ordinal);
    }

    [Fact]
    public void Audit_details_cut_long_text_and_skip_empty_requests()
    {
        var (details, reason) = AuditSanitizer.Sanitize(new Dictionary<string, object?> { ["notes"] = new string('n', 2000) });
        Assert.Null(reason);
        Assert.True(details!.Length < 600);
        Assert.Equal((null, null), AuditSanitizer.Sanitize(new Dictionary<string, object?>()));
    }

    // ---------- branding ----------

    [Theory]
    [InlineData("Najm", "نجم", "#0B5FFF", null, "ar", null)]
    [InlineData("Najm", "نجم", "#0b5fff", "https://cdn.example.com/l.png", "en", null)]
    [InlineData("", "نجم", "#0B5FFF", null, "ar", "appNameEn")]
    [InlineData("Najm", null, "#0B5FFF", null, "ar", "appNameAr")]
    [InlineData("Najm", "نجم", "0B5FFF", null, "ar", "primaryColor")]
    [InlineData("Najm", "نجم", "#0B5FF", null, "ar", "primaryColor")]
    [InlineData("Najm", "نجم", "#0B5FFF", "http://example.com/l.png", "ar", "logoUrl")]
    [InlineData("Najm", "نجم", "#0B5FFF", "javascript:alert(1)", "ar", "logoUrl")]
    [InlineData("Najm", "نجم", "#0B5FFF", null, "fr", "defaultLanguage")]
    public void Branding_values_are_checked(string? en, string? ar, string? color, string? logo, string? language, string? problem) =>
        Assert.Equal(problem, BrandingSettings.Problem(new BrandingValues(en, ar, color, logo, language)));
}
