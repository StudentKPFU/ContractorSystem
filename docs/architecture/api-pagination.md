# Пагинация API

Страничная пагинация используется списочными endpoint'ами Dispatch:

- `GET /api/v1/work-orders`;
- `GET /api/v1/me/work-orders`;
- `GET /api/v1/city/work-orders`;
- `GET /api/v1/city/manual-reviews`.

и Incident:

- `GET /api/v1/reports`;
- `GET /api/v1/me/incidents`;
- `GET /api/v1/city/incidents`.

## Запрос

| Параметр | Правило |
|---|---|
| `page` | Номер страницы, с 1. По умолчанию 1. |
| `pageSize` | Размер страницы, от 1 до 100. По умолчанию 20. |
| `sort` | Поле сортировки из whitelist конкретного списка. |
| `order` | `asc` или `desc`; по умолчанию зависит от поля/области списка. |

Неверные `page` или `pageSize` возвращают `400`. Страница за пределами диапазона
возвращает `200` с пустым `items`.

## Ответ

```json
{
  "items": [],
  "page": 1,
  "pageSize": 20,
  "totalCount": 42,
  "totalPages": 3
}
```

`totalCount` считается по тем же фильтрам, что и `items`. Если элементов нет,
`totalPages` равен 0.

## Устойчивость порядка

Сортировка всегда имеет tie-breaker по `id`, чтобы страницы не «плавали» при
равных значениях поля сортировки.

## Ограничение MVP

Используется page-based пагинация. Keyset/cursor можно добавить позже, когда
объём списков или требования к бесконечной ленте этого потребуют; контракт
`items/page/pageSize/totalCount/totalPages` при этом меняется отдельно.
