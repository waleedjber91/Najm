using Najm.BuildingBlocks.Domain;

namespace Najm.Modules.Administration.Application;

public static class AdministrationErrors
{
    public static Error BrandingInvalid(string field) => new(
        "administration.branding_invalid", ErrorType.Validation,
        new($"Check the branding ({field}): names up to 40 characters, colour like #0B5FFF, logo an https link, language ar or en.",
            $"تحقق من الهوية ({field}): الأسماء حتى 40 حرفاً، واللون مثل ‎#0B5FFF، والشعار رابط https، واللغة ar أو en."));

    public static readonly Error ConcurrentChange = new(
        "administration.concurrent_change", ErrorType.Conflict,
        new("Someone else changed this at the same time. Reload and try again.", "قام شخص آخر بالتعديل في نفس الوقت. أعد التحميل وحاول مرة أخرى."));
}
