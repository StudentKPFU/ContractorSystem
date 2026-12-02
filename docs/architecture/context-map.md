# Карта контекстов (DDD)

Разделение системы на ограниченные контексты и определение типов связей между ними.

## Контексты

| Контекст | Тип | Ответственность |
|---|---|---|
| **Incident** | Core | Обращения и инциденты |
| **Dispatch** | Core | Наряды, маршрутизация, SLA |
| **Billing** | Supporting | Штрафы и счета |
| **NSI** | Generic | Справочники и геоданные |
| **Audit** | Generic | Аудит и отчётность |
| **File Storage** | Generic | Файлы и метаданные |
| **Notification** | Generic | Доставка уведомлений |

## Типы связей

| Тип | Описание |
|---|---|
| **OHS** (Open Host Service) | Провайдер публикует стабильный контракт |
| **PL** (Published Language) | События имеют явную схему и версию |
| **Conformist** | Потребитель принимает модель провайдера без перевода |
| **ACL** (Anti-Corruption Layer) | Потребитель переводит чужую модель в собственную |
| **Customer/Supplier** | Провайдер учитывает потребности клиента |

## Связи между контекстами

| Источник | Получатель | Тип | Механизм |
|---|---|---|---|
| Incident | Dispatch | PL | Kafka `incident.events` |
| Dispatch | Incident | PL | Kafka `work-order.events` |
| Dispatch | Billing | PL + ACL | Kafka `work-order.events` |
| NSI | Dispatch | OHS + Conformist | gRPC для снимков, Kafka для сигнала об изменении |
| NSI | Incident | OHS + Conformist | Kafka `nsi.catalog.events` — только категории |
| File Storage | все | OHS | HTTP для выдачи ссылок, Kafka для статусов |
| Все Core | Audit | PL + Conformist | Kafka, отдельная consumer group |
| Все | Notify | PL + Customer/Supplier | Kafka |

## Границы ответственности

### Incident Service **владеет**
- Созданием и жизненным циклом инцидента
- Решением жителя по результату работ
- Окном подтверждения

### Incident Service **не знает**
- О нарядах и их статусах
- О назначенных исполнителях
- О нарушениях SLA

### Dispatch Service **владеет**
- Нарядами и их жизненным циклом
- Интервалами SLA
- Назначением исполнителей
- Ручным разбором

### Dispatch Service **не знает**
- О содержании обращений за пределами снимка ключевых полей
- О штрафах и их статусах
- О способах уведомления

## Чтение чужих данных

Сервисы **никогда** не читают таблицы друг друга. Данные передаются:
- через события Kafka;
- через HTTP/gRPC для снимков справочников;
- через проекции, обновляемые асинхронно.

## Схема

См. [../diagrams/contexts/context-map.mmd](../diagrams/contexts/context-map.mmd).
