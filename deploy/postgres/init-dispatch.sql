-- Dispatch Service: наряды, SLA, назначения, проекции справочников.
-- Геометрии зон и объектов — PostGIS (маршрутизация по зоне).
-- Пароль пользователя — переменная DISPATCH_DB_PASSWORD из окружения контейнера.

\set service_password `echo "$DISPATCH_DB_PASSWORD"`
CREATE USER dispatch_service WITH PASSWORD :'service_password';
CREATE DATABASE dispatch_db OWNER dispatch_service;

\connect dispatch_db

-- PostGIS только для сервисов, которым нужны геометрии (Dispatch, NSI).
CREATE EXTENSION IF NOT EXISTS postgis;
