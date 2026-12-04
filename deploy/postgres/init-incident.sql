-- Incident Service: обращения, инциденты, окна подтверждения.
-- Выполняется один раз при создании кластера (docker-entrypoint-initdb.d).
-- Схему создают миграции сервиса, здесь — только база и пользователь.
-- Пароль пользователя — переменная INCIDENT_DB_PASSWORD из окружения контейнера.

\set service_password `echo "$INCIDENT_DB_PASSWORD"`
CREATE USER incident_service WITH PASSWORD :'service_password';
CREATE DATABASE incident_db OWNER incident_service;
