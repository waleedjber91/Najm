using Najm.BuildingBlocks.Domain;
using Najm.Modules.Catalog.Domain;

namespace Najm.Modules.Catalog.Application;

public static class CatalogErrors
{
    public const int MaxNameLength = 100;
    public const int MaxDescriptionLength = 1000;
    public const int MaxFeatures = 20;
    public const int MaxFeatureLength = 200;
    public const decimal MaxPrice = 9999.999m;
    public const int MinDurationMinutes = 5;
    public const int MaxDurationMinutes = 480;

    public static readonly Error NotFound = new(
        "catalog.not_found", ErrorType.NotFound,
        new("The item was not found.", "العنصر غير موجود."));

    public static readonly Error NameInvalid = new(
        "catalog.name_invalid", ErrorType.Validation,
        new($"English and Arabic names are required (up to {MaxNameLength} characters).",
            $"الاسم بالإنجليزية والعربية مطلوب (حتى {MaxNameLength} حرفاً)."));

    public static readonly Error NameDuplicate = new(
        "catalog.name_duplicate", ErrorType.Conflict,
        new("An item with this name already exists.", "يوجد عنصر بهذا الاسم مسبقاً."));

    public static readonly Error DescriptionInvalid = new(
        "catalog.description_invalid", ErrorType.Validation,
        new($"Descriptions can be up to {MaxDescriptionLength} characters.",
            $"يمكن أن يصل الوصف إلى {MaxDescriptionLength} حرف."));

    public static readonly Error SortOrderInvalid = new(
        "catalog.sort_order_invalid", ErrorType.Validation,
        new("Sort order must be between 0 and 10000.", "يجب أن يكون الترتيب بين 0 و 10000."));

    public static readonly Error FeaturesInvalid = new(
        "catalog.features_invalid", ErrorType.Validation,
        new($"Up to {MaxFeatures} features, each with English and Arabic text (up to {MaxFeatureLength} characters).",
            $"حتى {MaxFeatures} ميزة، لكل منها نص بالإنجليزية والعربية (حتى {MaxFeatureLength} حرفاً)."));

    public static readonly Error ImageUrlInvalid = new(
        "catalog.image_url_invalid", ErrorType.Validation,
        new("Image URL must be an https:// address.", "يجب أن يكون رابط الصورة بصيغة https://."));

    public static readonly Error ServiceCategoryInvalid = new(
        "catalog.service_category_invalid", ErrorType.Validation,
        new("The service category does not exist.", "فئة الخدمة غير موجودة."));

    public static readonly Error PricesInvalid = new(
        "catalog.prices_invalid", ErrorType.Validation,
        new($"Each vehicle category may be priced once, with a price above 0 and up to {MaxPrice} JOD (max 3 decimals) and a duration of {MinDurationMinutes}–{MaxDurationMinutes} minutes.",
            $"يمكن تسعير كل فئة مركبة مرة واحدة، بسعر أكبر من 0 وحتى {MaxPrice} دينار (3 منازل عشرية كحد أقصى) ومدة من {MinDurationMinutes} إلى {MaxDurationMinutes} دقيقة."));

    public static readonly Error PriceVehicleCategoryInvalid = new(
        "catalog.price_vehicle_category_invalid", ErrorType.Validation,
        new("A price refers to a vehicle category that does not exist.", "أحد الأسعار يشير إلى فئة مركبة غير موجودة."));

    public static readonly Error VehicleMakeInvalid = new(
        "catalog.vehicle_make_invalid", ErrorType.Validation,
        new("Select a valid vehicle make.", "اختر نوع مركبة صحيحاً."));

    public static readonly Error VehicleModelInvalid = new(
        "catalog.vehicle_model_invalid", ErrorType.Validation,
        new("Select a valid model for this make.", "اختر طرازاً صحيحاً لهذا النوع."));

    public static readonly Error VehicleCategoryInvalid = new(
        "catalog.vehicle_category_invalid", ErrorType.Validation,
        new("Select a valid vehicle category.", "اختر فئة مركبة صحيحة."));

    public static readonly Error LogoInvalid = new(
        "catalog.logo_invalid", ErrorType.Validation,
        new("The logo must be a PNG, JPEG or WebP picture.", "يجب أن يكون الشعار صورة بصيغة PNG أو JPEG أو WebP."));

    public static readonly Error LogoTooLarge = new(
        "catalog.logo_too_large", ErrorType.Validation,
        new($"The logo can be up to {VehicleMakeLogos.MaxBytes / 1024} KB.", $"يمكن أن يصل حجم الشعار إلى {VehicleMakeLogos.MaxBytes / 1024} كيلوبايت."));

    public static readonly Error VehicleColorInvalid = new(
        "catalog.vehicle_color_invalid", ErrorType.Validation,
        new("Select a valid vehicle color.", "اختر لون مركبة صحيحاً."));
}
