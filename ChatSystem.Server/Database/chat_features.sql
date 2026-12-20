-- =====================================================================
-- Hoan thien chat: thu hoi, xoa phia minh, reaction, sticker, biet danh
-- Chay 1 lan tren database chatsystemdb (an toan neu chay lai).
-- =====================================================================
USE chatsystemdb;

-- 1) Reaction: moi nguoi toi da 1 cam xuc tren moi tin (1 Like, 2 Heart, 3 Haha, 4 Wow, 5 Sad, 6 Angry)
CREATE TABLE IF NOT EXISTS MessageReactions (
    MessageId BIGINT   NOT NULL,
    UserId    INT      NOT NULL,
    Reaction  TINYINT  NOT NULL,
    CreatedAt DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (MessageId, UserId)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- 2) Cac bang/cot sau DA duoc code cu dung, chi can ton tai (khong sua gi o day):
--    Messages.IsRecalled      -> thu hoi
--    Messages.MessageType     -> 0 = chu, 1 = sticker (Content chua ma sticker, vd "love")
--    MessageDeletions         -> xoa phia minh (nen co khoa (MessageId, UserId))
--    Friends.Nickname         -> biet danh (moi chieu ban be co mot dong rieng)
--
-- Neu MessageDeletions chua co khoa duy nhat, nen them de tranh trung dong:
--   ALTER TABLE MessageDeletions ADD UNIQUE KEY UX_MessageDeletions (MessageId, UserId);
