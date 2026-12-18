-- Handy queries for checking saved results.
USE precision_range;

-- Latest sessions.
SELECT * FROM session_summary ORDER BY started_at_utc DESC LIMIT 20;

-- Shots of the latest session.
SELECT ss.shot_number, ss.elapsed_s, ss.is_hit, ss.zone_number, ss.points
FROM session_shots ss
WHERE ss.session_id = (SELECT session_id FROM sessions ORDER BY started_at_utc DESC LIMIT 1)
ORDER BY ss.shot_number;

-- Best scores per shooter.
SELECT sh.display_name, MAX(s.total_score) AS best_score, COUNT(*) AS sessions
FROM sessions s
JOIN shooters sh ON sh.shooter_id = s.shooter_id
GROUP BY sh.display_name;
