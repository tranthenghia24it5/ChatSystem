-- Chat replies, forwarding, message search and BCrypt-compatible account storage.
-- Run once on chatsystemdb before deploying the updated Server.
USE chatsystemdb;

DROP PROCEDURE IF EXISTS AddChatColumnIfMissing;
DELIMITER //
CREATE PROCEDURE AddChatColumnIfMissing(IN tbl VARCHAR(64), IN col VARCHAR(64), IN ddl VARCHAR(255))
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM information_schema.COLUMNS
        WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = tbl AND COLUMN_NAME = col
    ) THEN
        SET @sql = CONCAT('ALTER TABLE `', tbl, '` ADD COLUMN `', col, '` ', ddl);
        PREPARE stmt FROM @sql;
        EXECUTE stmt;
        DEALLOCATE PREPARE stmt;
    END IF;
END//
DELIMITER ;

CALL AddChatColumnIfMissing('Messages', 'ReplyToMessageId', 'BIGINT NULL');
CALL AddChatColumnIfMissing('Messages', 'ForwardedFromMessageId', 'BIGINT NULL');
DROP PROCEDURE IF EXISTS AddChatColumnIfMissing;

-- BCrypt hashes are 60 characters; VARCHAR also accommodates future hash formats.
ALTER TABLE Users MODIFY COLUMN PasswordHash VARCHAR(100) NOT NULL;

-- The legacy 64-character SHA256 client pre-hashes remain valid and are upgraded
-- to BCrypt at the next successful login.
