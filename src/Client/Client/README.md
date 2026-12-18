# Консоль ручного теста

Локальный dev-only инструмент для ручной проверки API через Gateway.
Это не production UI и не замена задачам UI-01…UI-06.

## Запуск

1. Поднять зависимости и авторизацию:

   ```bash
   docker compose -f deploy/docker-compose.yml --profile auth --profile cache up -d
   ```

2. Обновить или переимпортировать realm `contractor`: в `deploy/keycloak/realm-export.json`
   у клиента `contractor-cli` должны быть mapper'ы `employeeId` и `organizationId`.
   Без них сервисы не увидят организацию сотрудника.

3. Запустить сервисы и Gateway, затем Client:

   ```bash
   dotnet run --project src/Client/Client
   ```

4. Открыть консоль через Gateway:

   <http://localhost:5233/manual/>

   Клиент слушает `http://localhost:5107`, но его статика проксируется Gateway.
   Все API-запросы идут через Gateway и его cookie-сессию.

## Вход

Кнопки аккаунтов захардкожены в `wwwroot/app.js`. Это локальные тестовые учётные данные.

| Аккаунт | Логин | Роль | Организация |
|---|---|---|---|
| Resident | `resident-01` | `Resident` | нет |
| ALD · Dispatcher | `ald-dispatcher-01` | `Dispatcher` | `ald` |
| ALD · Worker | `ald-worker-01` | `Worker` | `ald` |
| ALD · Foreman | `ald-foreman-01` | `Foreman` | `ald` |
| Water · Dispatcher | `water-dispatcher-01` | `Dispatcher` | `water` |
| Water · Worker | `water-worker-01` | `Worker` | `water` |
| CityAdmin | `city-admin-01` | `CityAdmin` | нет |

Житель создаётся отдельно:

```bash
./deploy/keycloak/create-resident.sh resident-01 'Resident!2026'
./deploy/keycloak/sync-roles.sh
```

`sync-roles.sh` нужно запускать после импорта LDAP-пользователей: без него у сотрудников
не будет realm-ролей.

Для входа через Gateway используется локальный `contractor-cli` с direct grant.
Production-клиент так не работает: там должен быть Authorization Code + PKCE.

## Как получить WorkOrderId

Отдельного списка нарядов пока нет. В форме Dispatch есть ручное поле `WorkOrderId`.

Удобный способ найти его:

1. Поднять Kafka UI:

   ```bash
   docker compose -f deploy/docker-compose.yml --profile tools up -d kafka-ui
   ```

2. Открыть <http://localhost:8090>.
3. Посмотреть топик `work-order.events`.
4. Скопировать `workOrderId` из события `WorkOrderAssigned` в поле формы.

В консоли также есть ссылка на Kafka UI.

## Что проверяется

- Incident: создание обращения.
- File Storage: создание upload-сессии, прямая загрузка в MinIO, подтверждение,
  получение URL вложения.
- Dispatch: чтение наряда, принятие и отклонение.
- NSI: получение снимка и публикация версии (под `CityAdmin`).

Для прямой загрузки в MinIO в dev разрешён CORS (`MINIO_API_CORS_ALLOW_ORIGIN`).
Файл отправляется в MinIO из браузера, а не через Gateway.

## Ограничения

- Это инструмент для локального тестирования, не production-клиент.
- Пароли и direct grant включены намеренно только для локального стенда.
- Не выставляйте `/manual` и `/manual-auth` в production.
