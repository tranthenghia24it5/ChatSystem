-- =====================================================================
-- Chat nhom (ban 2): quan tri vien, phe duyet thanh vien moi, so chua doc luu DB, tep trong nhom.
-- Chay SAU group_chat.sql va file_transfer.sql. An toan khi chay lai (them cot neu chua co).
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

-- Quan tri vien: GroupMembers.Role (0 = thanh vien, 1 = quan tri vien). Truong nhom = Groups.OwnerId.
CALL AddColumnIfMissing('GroupMembers', 'Role', 'TINYINT NOT NULL DEFAULT 0');

-- So tin chua doc luu trong DB: tin cua nhom co Id > LastReadMessageId la chua doc.
CALL AddColumnIfMissing('GroupMembers', 'LastReadMessageId', 'BIGINT NOT NULL DEFAULT 0');

-- Phe duyet thanh vien moi: bat = thanh vien thuong them ban phai cho quan tri vien duyet.
CALL AddColumnIfMissing('Groups', 'RequireApproval', 'TINYINT NOT NULL DEFAULT 0');

-- Tep / anh gui trong nhom.
CALL AddColumnIfMissing('ChatFiles', 'GroupId', 'INT NULL');

DROP PROCEDURE IF EXISTS AddColumnIfMissing;

-- Yeu cau them thanh vien dang cho duyet (Status: 0 cho duyet, 1 da duyet, 2 tu choi).
CREATE TABLE IF NOT EXISTS GroupJoinRequests (
    Id          INT      NOT NULL AUTO_INCREMENT PRIMARY KEY,
    GroupId     INT      NOT NULL,
    UserId      INT      NOT NULL,          -- nguoi duoc moi vao nhom
    RequestedBy INT      NOT NULL,          -- thanh vien da de xuat
    Status      TINYINT  NOT NULL DEFAULT 0,
    CreatedAt   DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    KEY IX_GroupJoinRequests_Group (GroupId, Status)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Tin da co san trong nhom (neu co) tinh la "da doc" cho thanh vien hien tai:
UPDATE GroupMembers gm
SET gm.LastReadMessageId = COALESCE((SELECT MAX(m.Id) FROM Messages m WHERE m.GroupId = gm.GroupId), 0)
WHERE gm.LastReadMessageId = 0;
