# Геофикстура NSI: Деревня Универсиады (Казань)

`kzn-universiade.geojson` — единый `FeatureCollection` для загрузки скриптом
[`../seed.py`](../seed.py). Координаты — WGS84 (GeoJSON `[долгота, широта]`).

Типы features (`properties.featureType`):

- `city` — город `KZN` (Казань, `Europe/Moscow`) с границей в `MultiPolygon`;
- `street` — улица с осевой линией `LineString` и русским названием;
- `facility` — объект инфраструктуры: `assetKindCode`, `name`, `responsibilities`
  (список `{categoryCode, organizationCode, priority}`), при необходимости `description`,
  `street`, `house`, `floors`, `yearBuilt`, `lengthMeters`, `areaSqm`, `locationText`;
- `coverageArea` — зона обслуживания (`Polygon`/`MultiPolygon`): `organizationCode`,
  `priority`, `coversAllCategories`, `categories` (коды категорий), при необходимости
  `validFrom`, `validTo`.

Все пять видов геометрий из ADR-028 представлены объектами с соответствующими видами:
`Point`, `LineString`, `MultiLineString`, `Polygon`, `MultiPolygon`.
Улицы и ориентиры квартала взяты из OpenStreetMap (© OpenStreetMap contributors, ODbL);
инженерные сети, границы домов и часть адресов — учебная схема для демонстрации
маршрутизации. После изменения фикстуры выполните `./deploy/nsi/seed.py --reset`.
