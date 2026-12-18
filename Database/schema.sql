-- Precision Range results database (MySQL 8.0 or later).
-- Stores session results only. Trajectories, aim positions and replay data stay in the local history files.
-- Safe to run again: nothing is dropped.

CREATE DATABASE IF NOT EXISTS precision_range
    CHARACTER SET utf8mb4
    COLLATE utf8mb4_0900_ai_ci;

USE precision_range;

CREATE TABLE IF NOT EXISTS shooters (
    shooter_id   VARCHAR(32)  NOT NULL,
    display_name VARCHAR(64)  NOT NULL,
    created_at   TIMESTAMP    NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at   TIMESTAMP    NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    PRIMARY KEY (shooter_id)
) ENGINE = InnoDB;

CREATE TABLE IF NOT EXISTS sessions (
    session_id         CHAR(36)          NOT NULL,
    shooter_id         VARCHAR(32)       NOT NULL,
    scenario_name      VARCHAR(64)       NOT NULL,
    target_distance_m  DECIMAL(7,3)      NOT NULL,
    started_at_utc     DATETIME(3)       NOT NULL,
    ended_at_utc       DATETIME(3)       NOT NULL,
    active_duration_s  DECIMAL(8,3)      NOT NULL,
    end_reason         VARCHAR(24)       NOT NULL,
    time_limit_s       DECIMAL(8,3)      NOT NULL,
    max_shots          SMALLINT UNSIGNED NOT NULL,
    shot_count         SMALLINT UNSIGNED NOT NULL,
    hit_count          SMALLINT UNSIGNED NOT NULL,
    total_score        INT UNSIGNED      NOT NULL,
    saved_at           TIMESTAMP         NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    PRIMARY KEY (session_id),
    KEY ix_sessions_shooter_started (shooter_id, started_at_utc),
    CONSTRAINT fk_sessions_shooter FOREIGN KEY (shooter_id) REFERENCES shooters (shooter_id)
) ENGINE = InnoDB;

CREATE TABLE IF NOT EXISTS session_shots (
    session_id   CHAR(36)          NOT NULL,
    shot_number  SMALLINT UNSIGNED NOT NULL,
    shot_id      CHAR(36)          NOT NULL,
    elapsed_s    DECIMAL(8,3)      NOT NULL,
    fired_at_utc DATETIME(3)       NOT NULL,
    is_hit       BOOLEAN           NOT NULL,
    zone_number  TINYINT UNSIGNED  NOT NULL,
    points       TINYINT UNSIGNED  NOT NULL,
    PRIMARY KEY (session_id, shot_number),
    UNIQUE KEY ux_session_shots_shot_id (shot_id),
    CONSTRAINT fk_session_shots_session FOREIGN KEY (session_id) REFERENCES sessions (session_id) ON DELETE CASCADE
) ENGINE = InnoDB;

-- One line per session, for quick checks.
CREATE OR REPLACE VIEW session_summary AS
SELECT s.session_id,
       sh.display_name AS shooter,
       s.started_at_utc,
       s.end_reason,
       s.shot_count,
       s.hit_count,
       s.total_score,
       ROUND(s.active_duration_s, 1) AS duration_s
FROM sessions s
JOIN shooters sh ON sh.shooter_id = s.shooter_id;
