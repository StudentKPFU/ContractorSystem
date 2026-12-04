-- Billing Service: договоры, штрафы, счета.
-- Пароль пользователя — переменная BILLING_DB_PASSWORD из окружения контейнера.

\set service_password `echo "$BILLING_DB_PASSWORD"`
CREATE USER billing_service WITH PASSWORD :'service_password';
CREATE DATABASE billing_db OWNER billing_service;
