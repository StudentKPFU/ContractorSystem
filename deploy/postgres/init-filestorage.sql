-- File Storage Service: вложения и сессии загрузки.
-- Сами файлы хранятся в MinIO, в базе — только метаданные.
-- Пароль пользователя — переменная FILESTORAGE_DB_PASSWORD из окружения контейнера.

\set service_password `echo "$FILESTORAGE_DB_PASSWORD"`
CREATE USER filestorage_service WITH PASSWORD :'service_password';
CREATE DATABASE filestorage_db OWNER filestorage_service;
