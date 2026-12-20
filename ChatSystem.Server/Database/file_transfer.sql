-- =====================================================================
-- Gui file & anh. Chay 1 lan tren database chatsystemdb (an toan neu chay lai).
-- Tin nhan: Messages.MessageType = 2 (anh) hoac 3 (tep); Messages.Content la JSON
-- {"FileId":..,"Name":..,"Size":..,"Mime":..,"IsImage":..,"Width":..,"Height":..}
-- File that nam trong thu muc Storage canh file .exe cua Server (ServerConfig.StoragePath).
-- =====================================================================
USE chatsystemdb;

CREATE TABLE IF NOT EXISTS ChatFiles (
    Id         BIGINT       NOT NULL AUTO_INCREMENT PRIMARY KEY,
    SenderId   INT          NOT NULL,
    ReceiverId INT          NOT NULL,
    MessageId  BIGINT       NULL,                 -- gan sau khi tao tin nhan
    FileName   VARCHAR(255) NOT NULL,             -- ten that nguoi dung thay
    StoredPath VARCHAR(500) NOT NULL,             -- duong dan tuong doi trong Storage
    ThumbPath  VARCHAR(500) NULL,                 -- anh thu nho (chi anh)
    MimeType   VARCHAR(100) NOT NULL,
    FileSize   BIGINT       NOT NULL,
    IsImage    TINYINT      NOT NULL DEFAULT 0,
    Width      INT          NULL,
    Height     INT          NULL,
    CreatedAt  DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    KEY IX_ChatFiles_Message (MessageId),
    KEY IX_ChatFiles_Sender (SenderId)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Neu cot Messages.Content la VARCHAR ngan, can du cho ~300 ky tu JSON (TEXT la tot nhat):
--   ALTER TABLE Messages MODIFY Content TEXT NOT NULL;
