-- Notify Service: уведомления, подписки, попытки доставки.
-- Пароль пользователя — переменная NOTIFY_DB_PASSWORD из окружения контейнера.

\set service_password `echo "$NOTIFY_DB_PASSWORD"`
CREATE USER notify_service WITH PASSWORD :'service_password';
CREATE DATABASE notify_db OWNER notify_service;
