-- NSI Service: справочники, объекты, зоны покрытия, сотрудники.
-- Геометрии зон и объектов — PostGIS.
-- Пароль пользователя — переменная NSI_DB_PASSWORD из окружения контейнера.

\set service_password `echo "$NSI_DB_PASSWORD"`
CREATE USER nsi_service WITH PASSWORD :'service_password';
CREATE DATABASE nsi_db OWNER nsi_service;

\connect nsi_db

-- PostGIS только для сервисов, которым нужны геометрии (Dispatch, NSI).
CREATE EXTENSION IF NOT EXISTS postgis;
