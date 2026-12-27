CREATE DATABASE user_management_db;


CREATE TABLE users (
    id                 SERIAL       PRIMARY KEY,
    name               VARCHAR(200) NOT NULL,
    email              VARCHAR(256) NOT NULL,
    password_hash      TEXT         NOT NULL,
    status             INTEGER      NOT NULL DEFAULT 0,
    registered_at      TIMESTAMPTZ  NOT NULL DEFAULT NOW(),
    last_login_at      TIMESTAMPTZ  NULL,
    verification_token VARCHAR(100) NULL
);

CREATE UNIQUE INDEX ix_users_email_unique
ON users (email);