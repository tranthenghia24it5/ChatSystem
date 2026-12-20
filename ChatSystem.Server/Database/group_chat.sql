-- =====================================================================
-- Chat nhom. Chay 1 lan tren chatsystemdb (an toan neu chay lai).
--
-- LUU Y: schema cua ban co the DA co `Groups` / GroupMembers (Messages.GroupId va Groups.IsDisbanded
-- da duoc code cu dung). Lenh CREATE ... IF NOT EXISTS ben duoi se khong dong den bang da co.
-- Code Server (Data/Repositories/GroupRepository.cs) can cac cot sau:
--   `Groups`      : Id (tu tang), Name, OwnerId, CreatedAt (mac dinh = bay gio), IsDisbanded
--   GroupMembers  : GroupId, UserId   (nen co khoa chinh (GroupId, UserId))
--   Messages      : GroupId (tin nhom: ReceiverId de NULL -> cot ReceiverId phai cho phep NULL)
-- Neu ten cot khac, sua trong GroupRepository.cs (chi 1 file).
-- =====================================================================
USE chatsystemdb;

CREATE TABLE IF NOT EXISTS `Groups` (
    Id          INT          NOT NULL AUTO_INCREMENT PRIMARY KEY,
    Name        VARCHAR(100) NOT NULL,
    OwnerId     INT          NOT NULL,
    CreatedAt   DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    IsDisbanded TINYINT      NOT NULL DEFAULT 0
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS GroupMembers (
    GroupId  INT      NOT NULL,
    UserId   INT      NOT NULL,
    JoinedAt DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (GroupId, UserId),
    KEY IX_GroupMembers_User (UserId)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Tin nhom khong co nguoi nhan don le:
--   ALTER TABLE Messages MODIFY ReceiverId INT NULL;
-- Tang toc doc lich su nhom:
--   CREATE INDEX IX_Messages_Group ON Messages (GroupId, Id);
