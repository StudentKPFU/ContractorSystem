# Схемы последовательностей

## Создание и маршрутизация

| Файл | Сценарий |
|---|---|
| [create-incident-route.mmd](create-incident-route.mmd) | Житель создаёт обращение → инцидент → маршрутизация |

## Жизненный цикл наряда

| Файл | Сценарий |
|---|---|
| [work-order-overview.mmd](work-order-overview.mmd) | Обзор жизненного цикла наряда и инцидента |
| [work-order-accept-reject.mmd](work-order-accept-reject.mmd) | Принятие или отклонение наряда организацией |
| [work-order-crew-assignment.mmd](work-order-crew-assignment.mmd) | Назначение внутри бригад (MVP, без внешних организаций) |
| [work-order-execution.mmd](work-order-execution.mmd) | Выполнение, отчёт и проверка диспетчером |
| [work-order-resident-closure.mmd](work-order-resident-closure.mmd) | Подтверждение жителем и спор |

## Правила, отражённые в схемах

- SLA не сбрасывается при принятии наряда и при отклонении отчёта исполнителя.
- При отклонении наряда организация сбрасывает SLA, заявка уходит в ручной разбор.
- После закрытия наряда инцидент остаётся открытым до подтверждения или окна 7 дней.
