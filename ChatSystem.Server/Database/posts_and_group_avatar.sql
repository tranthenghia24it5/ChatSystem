-- =====================================================================
-- Bai dang tren trang ca nhan (kem tha cam xuc) + anh dai dien cua nhom.
-- Chay SAU profile.sql. An toan khi chay lai. Dung DELIMITER nen chay trong MySQL Workbench / mysql CLI.
-- =====================================================================
USE chatsystemdb;

DROP PROCEDURE IF EXISTS AddColumnIfMissing;
DELIMITER //
CREATE PROCEDURE AddColumnIfMissing(IN tbl VARCHAR(64), IN col VARCHAR(64), IN ddl VARCHAR(255))
BEGIN
    IF NOT EXISTS (SELECT 1 FROM information_schema.COLUMNS
                   WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = tbl AND COLUMN_NAME = col) THEN
        SET @sql = CONCAT('ALTER TABLE `', tbl, '` ADD COLUMN `', col, '` ', ddl);
        PREPARE st FROM @sql;
        EXECUTE st;
        DEALLOCATE PREPARE st;
    END IF;
END//
DELIMITER ;

-- Anh dai dien cua nhom (file nam trong Storage/avatars cua Server)
CALL AddColumnIfMissing('Groups', 'AvatarPath',    'VARCHAR(255) NULL');
CALL AddColumnIfMissing('Groups', 'AvatarVersion', 'INT NOT NULL DEFAULT 0');

DROP PROCEDURE IF EXISTS AddColumnIfMissing;

-- Bai viet. Visibility: 0 cong khai, 1 chi ban be. Xoa bai = IsDeleted = 1 (anh bi xoa khoi dia).
CREATE TABLE IF NOT EXISTS Posts (
    Id          BIGINT        NOT NULL AUTO_INCREMENT PRIMARY KEY,
    UserId      INT           NOT NULL,
    Content     VARCHAR(2000) NOT NULL,
    ImagePath   VARCHAR(255)  NULL,
    ImageWidth  INT           NULL,
    ImageHeight INT           NULL,
    Visibility  TINYINT       NOT NULL DEFAULT 0,
    IsDeleted   TINYINT       NOT NULL DEFAULT 0,
    CreatedAt   DATETIME      NOT NULL DEFAULT CURRENT_TIMESTAMP,
    KEY IX_Posts_User (UserId, Id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Cam xuc tren bai viet: moi nguoi toi da 1 cam xuc / bai (1 Like, 2 Heart, 3 Haha, 4 Wow, 5 Sad, 6 Angry)
CREATE TABLE IF NOT EXISTS PostReactions (
    PostId       BIGINT   NOT NULL,
    UserId       INT      NOT NULL,
    ReactionType TINYINT  NOT NULL,
    CreatedAt    DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (PostId, UserId)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
