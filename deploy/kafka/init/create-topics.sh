#!/bin/sh
# Создаёт топики из таблиц «Топики» и «Служебные топики» в docs/events/catalog.md.
#
# Каталог событий — единственный источник истины: топики не перечисляются
# здесь повторно. Строки таблиц «| `topic.name` | Владелец | Ключ |» из
# раздела «Топики» и DLQ-топики «| `topic.name.dlq` | ... |» публикуются в Kafka
# с idempotent-флагом, поэтому повторный запуск безопасен.

set -eu

BOOTSTRAP="${KAFKA_BOOTSTRAP:-kafka:19092}"
CATALOG="${CATALOG_PATH:-/catalog/catalog.md}"
PARTITIONS="${KAFKA_TOPIC_PARTITIONS:-6}"
REPLICATION="${KAFKA_TOPIC_REPLICATION_FACTOR:-1}"

echo "Ожидание Kafka ${BOOTSTRAP}..."
until /opt/kafka/bin/kafka-topics.sh --bootstrap-server "$BOOTSTRAP" --list >/dev/null 2>&1; do
    sleep 2
done

topics=$(grep -E '^\| `[a-z][a-z0-9.-]+\.(events|dlq)` \|' "$CATALOG" | sed -E 's/^\| `([^`]+)`.*/\1/')

if [ -z "$topics" ]; then
    echo "В ${CATALOG} не найдена таблица топиков." >&2
    exit 1
fi

for topic in $topics; do
    echo "Создание топика ${topic} (partitions=${PARTITIONS}, replication=${REPLICATION})..."
    /opt/kafka/bin/kafka-topics.sh --bootstrap-server "$BOOTSTRAP" \
        --create --if-not-exists \
        --topic "$topic" \
        --partitions "$PARTITIONS" \
        --replication-factor "$REPLICATION"
done

echo "Готово. Топики:"
/opt/kafka/bin/kafka-topics.sh --bootstrap-server "$BOOTSTRAP" --list
