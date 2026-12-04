-- Audit Service: неизменяемый журнал событий и проекции.
-- Пароль пользователя — переменная AUDIT_DB_PASSWORD из окружения контейнера.

\set service_password `echo "$AUDIT_DB_PASSWORD"`
CREATE USER audit_service WITH PASSWORD :'service_password';
CREATE DATABASE audit_db OWNER audit_service;
