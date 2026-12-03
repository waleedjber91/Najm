# Catalog, coverage, vehicles & addresses API (Phase 2)

Base path `/api/v1`. Conventions (errors, `Accept-Language`, auth) are in [identity.md](identity.md).
All prices are **JOD** with up to 3 decimals (fils).

## Public catalog (no sign-in needed)

Only active items are returned. `name`/`description`/`features` follow `Accept-Language`.

| Endpoint | Notes |
|---|---|
| `GET /catalog/categories` | Service categories (exterior, interior, steam, polishing, detailing, …) |
| `GET /catalog/packages?categoryId=&vehicleCategoryId=` | With `vehicleCategoryId`, only packages bookable for that vehicle, with only that price |
| `GET /catalog/packages/{id}?vehicleCategoryId=` | `404 catalog.not_found` if inactive or not priced for the vehicle |
| `GET /catalog/extras?vehicleCategoryId=` | Optional add-ons, available with any package |
| `GET /catalog/vehicle-categories` | Sedan, SUV, … (drives price and duration) |
| `GET /catalog/vehicle-makes` | |
| `GET /catalog/vehicle-makes/{makeId}/models` | Empty if the make is inactive |
| `GET /catalog/vehicle-colors` | |

Package shape:

```json
{
  "id": "…", "categoryId": "…", "name": "غسيل سريع", "description": null, "imageUrl": null,
  "features": ["غسيل بالرغوة"],
  "prices": [{ "vehicleCategoryId": "…", "vehicleCategoryName": "سيدان", "price": 7.5, "durationMinutes": 45 }]
}
```

A package or extra appears for a vehicle only if it has a price for that vehicle's category.

## Coverage

`GET /coverage/check?latitude=31.95&longitude=35.875` →
`{ "isCovered": true, "serviceArea": { "id": "…", "name": "عبدون" } }`

Call this for a GPS location, map pin or saved address before showing booking options. Both parameters are
required (`400` otherwise).

## My addresses (`Customer` role)

| Endpoint | Notes |
|---|---|
| `GET /me/addresses` | Default first |
| `POST /me/addresses` | Body below. Returns `201`. The first address is always the default. `isDefault: true` takes over the default |
| `GET /me/addresses/{id}` | |
| `PUT /me/addresses/{id}` | Replaces all fields; `isDefault` is ignored |
| `POST /me/addresses/{id}/default` | |
| `DELETE /me/addresses/{id}` | `204`. Removed from the list (history kept). If it was the default, the oldest remaining becomes default |

```json
{
  "label": "Home", "latitude": 31.95, "longitude": 35.875,
  "street": null, "buildingNumber": "12", "floor": "3", "apartment": "5", "landmark": "Near 3rd circle",
  "accessInstructions": "Ring twice", "gateCode": null, "parkingDetails": null, "isDefault": false
}
```

Addresses outside service areas can be saved; use the coverage check to decide what to offer.
Limits: 20 addresses; label ≤ 50 chars; other fields ≤ 100; access instructions ≤ 500.

## My vehicles (`Customer` role)

Same endpoint pattern as addresses, under `/me/vehicles`. Body:

```json
{ "vehicleCategoryId": "…", "makeId": "…", "modelId": "…", "colorId": "…", "year": 2021, "plateNumber": "12-34567", "isDefault": false }
```

Response names follow `Accept-Language`:

```json
{
  "id": "…", "vehicleCategory": { "id": "…", "name": "سيدان" }, "make": { "id": "…", "name": "تويوتا" },
  "model": { "id": "…", "name": "كورولا" }, "color": { "id": "…", "name": "أبيض" },
  "year": 2021, "plateNumber": "12-34567", "isDefault": true
}
```

- **Plate numbers** accept Arabic or English digits and letters, with spaces, `-` or `/` as separators. They are stored
  normalized: `"١٢ ٣٤٥٦٧"` → `"12-34567"`. Each plate can be saved once per customer.
- If an admin deactivates a make, model, color or category, existing vehicles keep it, but new selections must
  be active.
- Limit: 10 vehicles. Year 1950 to next year.

## Error codes

| Code | HTTP |
|---|---|
| `customers.address_not_found`, `customers.vehicle_not_found` | 404 |
| `customers.address_label_invalid`, `customers.address_location_invalid`, `customers.address_details_invalid` | 400 |
| `customers.plate_invalid`, `customers.vehicle_year_invalid` | 400 |
| `catalog.vehicle_category_invalid`, `catalog.vehicle_make_invalid`, `catalog.vehicle_model_invalid`, `catalog.vehicle_color_invalid` | 400 |
| `customers.plate_duplicate`, `customers.address_limit`, `customers.vehicle_limit` | 409 |
| `coverage.location_invalid` | 400 |

## Admin (`Admin` role)

Nothing is hard-deleted. To deactivate an item, PUT it with `isActive: false`. Admin responses include both
languages (`nameEn`/`nameAr`, …).

| Resource | Endpoints |
|---|---|
| Service categories | `GET/POST /admin/catalog/categories`, `GET/PUT /admin/catalog/categories/{id}` |
| Vehicle categories | `…/admin/vehicle-categories` |
| Vehicle makes | `…/admin/vehicle-makes` |
| Vehicle models | `…/admin/vehicle-models` (`GET ?makeId=`); body adds `makeId` |
| Vehicle colors | `…/admin/vehicle-colors` |
| Packages | `…/admin/catalog/packages` |
| Extras | `…/admin/catalog/extras` |
| Service areas | `…/admin/service-areas` |

Lookup body: `{ "nameEn", "nameAr", "sortOrder": 0, "isActive": true }`. Names must be unique in each list,
ignoring case; model names are unique per make.

Package body:

```json
{
  "categoryId": "…", "nameEn": "Express Wash", "nameAr": "غسيل سريع",
  "descriptionEn": "…", "descriptionAr": "…", "imageUrl": "https://…",
  "features": [{ "en": "Foam wash", "ar": "غسيل بالرغوة" }],
  "prices": [{ "vehicleCategoryId": "…", "price": 7.5, "durationMinutes": 45 }],
  "sortOrder": 0, "isActive": true
}
```

`prices` replaces the whole price list. Each vehicle category can appear once. Price must be > 0 and ≤ 9999.999
with at most 3 decimals. Duration is 5–480 minutes. Up to 20 features. `imageUrl` must be `https://` (image upload
comes with object storage in a later phase). Extras use the same body without `categoryId`, `imageUrl` and
`features`.

Service area body: `{ "nameEn", "nameAr", "isActive", "boundary": [{ "latitude", "longitude" }, …] }`. The boundary
needs 3–500 points in order, inside Jordan. A repeated closing point is allowed. Overlapping areas are allowed;
the oldest matching area is reported.

Catalog errors: `catalog.not_found` (404), `catalog.name_duplicate` (409), and `catalog.name_invalid`,
`catalog.description_invalid`, `catalog.sort_order_invalid`, `catalog.features_invalid`,
`catalog.image_url_invalid`, `catalog.service_category_invalid`, `catalog.prices_invalid`,
`catalog.price_vehicle_category_invalid` (400). Coverage: `coverage.not_found`, `coverage.name_invalid`,
`coverage.boundary_invalid`.
