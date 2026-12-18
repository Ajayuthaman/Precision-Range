-- Creates the account the game connects with. Run once as an administrator (for example root),
-- after replacing the password below with one of your own. Do not commit your real password.

CREATE USER IF NOT EXISTS 'precision_range'@'localhost' IDENTIFIED BY 'change-this-password';
GRANT SELECT, INSERT, UPDATE, DELETE ON precision_range.* TO 'precision_range'@'localhost';
