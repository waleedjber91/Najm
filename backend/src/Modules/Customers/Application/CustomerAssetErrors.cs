using Najm.BuildingBlocks.Domain;

namespace Najm.Modules.Customers.Application;

public static class CustomerAssetErrors
{
    public const int MaxAddresses = 20;
    public const int MaxVehicles = 10;
    public const int MinVehicleYear = 1950;

    public static readonly Error AddressNotFound = new(
        "customers.address_not_found", ErrorType.NotFound,
        new("The address was not found.", "العنوان غير موجود."));

    public static readonly Error AddressLabelInvalid = new(
        "customers.address_label_invalid", ErrorType.Validation,
        new("Give the address a name (up to 50 characters), e.g. Home.", "أدخل اسماً للعنوان (حتى 50 حرفاً)، مثل: المنزل."));

    public static readonly Error AddressLocationInvalid = new(
        "customers.address_location_invalid", ErrorType.Validation,
        new("The map location is not valid.", "الموقع على الخريطة غير صالح."));

    public static readonly Error AddressDetailsInvalid = new(
        "customers.address_details_invalid", ErrorType.Validation,
        new("Address details are too long (100 characters each, 500 for access instructions).",
            "تفاصيل العنوان طويلة جداً (100 حرف لكل حقل، و500 لتعليمات الوصول)."));

    public static readonly Error AddressLimit = new(
        "customers.address_limit", ErrorType.Conflict,
        new($"You can save up to {MaxAddresses} addresses.", $"يمكنك حفظ {MaxAddresses} عنواناً كحد أقصى."));

    public static readonly Error VehicleNotFound = new(
        "customers.vehicle_not_found", ErrorType.NotFound,
        new("The vehicle was not found.", "المركبة غير موجودة."));

    public static readonly Error VehicleLimit = new(
        "customers.vehicle_limit", ErrorType.Conflict,
        new($"You can save up to {MaxVehicles} vehicles.", $"يمكنك حفظ {MaxVehicles} مركبات كحد أقصى."));

    public static readonly Error PlateInvalid = new(
        "customers.plate_invalid", ErrorType.Validation,
        new("Enter the plate number using letters and numbers, e.g. 12-34567.", "أدخل رقم اللوحة بالأحرف والأرقام، مثل: 12-34567."));

    public static readonly Error PlateDuplicate = new(
        "customers.plate_duplicate", ErrorType.Conflict,
        new("You already saved a vehicle with this plate number.", "لديك مركبة محفوظة بنفس رقم اللوحة."));

    public static readonly Error YearInvalid = new(
        "customers.vehicle_year_invalid", ErrorType.Validation,
        new("Enter a valid manufacture year.", "أدخل سنة صنع صحيحة."));
}
