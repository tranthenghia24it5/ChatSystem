-- =====================================================================
-- Trang ca nhan: gioi thieu, gioi tinh, ngay sinh, so dien thoai, phien ban anh dai dien.
-- Chay 1 lan tren chatsystemdb (an toan khi chay lai). Dung DELIMITER nen chay trong MySQL Workbench / mysql CLI.
-- Anh dai dien luu thanh file trong Storage/avatars cua Server; Users.AvatarPath chi giu duong dan tuong doi.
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

CALL AddColumnIfMissing('Users', 'AvatarPath',    'VARCHAR(255) NULL');            -- thuong da co san
CALL AddColumnIfMissing('Users', 'AvatarVersion', 'INT NOT NULL DEFAULT 0');       -- tang moi lan doi / xoa anh
CALL AddColumnIfMissing('Users', 'Bio',           'VARCHAR(200) NULL');            -- gioi thieu ban than
CALL AddColumnIfMissing('Users', 'Gender',        'TINYINT NOT NULL DEFAULT 0');   -- 0 chua cho biet, 1 nam, 2 nu, 3 khac
CALL AddColumnIfMissing('Users', 'BirthDate',     'DATE NULL');
CALL AddColumnIfMissing('Users', 'Phone',         'VARCHAR(20) NULL');

DROP PROCEDURE IF EXISTS AddColumnIfMissing;
