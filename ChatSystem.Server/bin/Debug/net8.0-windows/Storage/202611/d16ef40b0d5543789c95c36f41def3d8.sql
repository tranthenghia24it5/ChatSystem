-- phpMyAdmin SQL Dump
-- version 5.2.1
-- https://www.phpmyadmin.net/
--
-- Máy chủ: 127.0.0.1
-- Thời gian đã tạo: Th10 17, 2026 lúc 02:45 AM
-- Phiên bản máy phục vụ: 9.2.0
-- Phiên bản PHP: 8.2.12

SET SQL_MODE = "NO_AUTO_VALUE_ON_ZERO";
START TRANSACTION;
SET time_zone = "+00:00";


/*!40101 SET @OLD_CHARACTER_SET_CLIENT=@@CHARACTER_SET_CLIENT */;
/*!40101 SET @OLD_CHARACTER_SET_RESULTS=@@CHARACTER_SET_RESULTS */;
/*!40101 SET @OLD_COLLATION_CONNECTION=@@COLLATION_CONNECTION */;
/*!40101 SET NAMES utf8mb4 */;

--
-- Cơ sở dữ liệu: `chatsystemdb`
--

-- --------------------------------------------------------

--
-- Cấu trúc bảng cho bảng `blacklistwords`
--

CREATE TABLE `blacklistwords` (
  `Id` int NOT NULL,
  `Word` varchar(100) COLLATE utf8mb4_unicode_ci NOT NULL,
  `AddedBy` int DEFAULT NULL,
  `CreatedAt` datetime NOT NULL DEFAULT (utc_timestamp())
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

--
-- Đang đổ dữ liệu cho bảng `blacklistwords`
--

INSERT INTO `blacklistwords` (`Id`, `Word`, `AddedBy`, `CreatedAt`) VALUES
(1, 'lon', NULL, '2026-11-10 07:30:25');

-- --------------------------------------------------------

--
-- Cấu trúc bảng cho bảng `chatfiles`
--

CREATE TABLE `chatfiles` (
  `Id` bigint NOT NULL,
  `SenderId` int NOT NULL,
  `ReceiverId` int NOT NULL,
  `MessageId` bigint DEFAULT NULL,
  `FileName` varchar(255) NOT NULL,
  `StoredPath` varchar(500) NOT NULL,
  `ThumbPath` varchar(500) DEFAULT NULL,
  `MimeType` varchar(100) NOT NULL,
  `FileSize` bigint NOT NULL,
  `IsImage` tinyint NOT NULL DEFAULT '0',
  `Width` int DEFAULT NULL,
  `Height` int DEFAULT NULL,
  `CreatedAt` datetime NOT NULL DEFAULT CURRENT_TIMESTAMP,
  `GroupId` int DEFAULT NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;

--
-- Đang đổ dữ liệu cho bảng `chatfiles`
--

INSERT INTO `chatfiles` (`Id`, `SenderId`, `ReceiverId`, `MessageId`, `FileName`, `StoredPath`, `ThumbPath`, `MimeType`, `FileSize`, `IsImage`, `Width`, `Height`, `CreatedAt`, `GroupId`) VALUES
(1, 4, 15, 50, 'rvtool247.py', '202611/28f502dd2abb46a68fb53e8607fb4211.py', NULL, 'application/octet-stream', 628866, 0, 0, 0, '2026-11-14 22:05:26', NULL),
(2, 4, 15, 51, 'Screenshot 2026-11-14 213852.png', '202611/b3c6ef7d792b4a2d9c72e3afc34f2373.png', '202611/b3c6ef7d792b4a2d9c72e3afc34f2373_thumb.png', 'image/png', 63148, 1, 513, 345, '2026-11-14 22:05:48', NULL),
(3, 4, 15, 57, 'Screenshot 2026-11-14 211400.png', '202611/61afbb65edd94bb9b2aa3ceba57c7394.png', '202611/61afbb65edd94bb9b2aa3ceba57c7394_thumb.png', 'image/png', 9330, 1, 252, 166, '2026-11-14 22:12:25', NULL),
(4, 4, 15, 58, 'ChatSystem.zip', '202611/26aa25718c43404cbaffeaaf855ba308.zip', NULL, 'application/zip', 161032, 0, 0, 0, '2026-11-14 22:12:35', NULL),
(5, 4, 15, 66, 'rvtool247.py', '202611/45bce65a69794c789e3d6d74ded71a71.py', NULL, 'application/octet-stream', 628866, 0, 0, 0, '2026-11-14 22:20:19', NULL),
(6, 4, 15, 70, 'MTool-Max_2.6.9_Crack_sign.apk', '202611/e559cc262e5f45a9abb3fd227ade9a4e.apk', NULL, 'application/octet-stream', 13516767, 0, 0, 0, '2026-11-16 20:19:52', NULL),
(7, 4, 0, 72, 'ChatSystem.zip', '202611/da51441da7c74750af6f16226eb8d5fd.zip', NULL, 'application/zip', 190981, 0, 0, 0, '2026-11-17 08:32:38', 1);

-- --------------------------------------------------------

--
-- Cấu trúc bảng cho bảng `friends`
--

CREATE TABLE `friends` (
  `UserId` int NOT NULL,
  `FriendId` int NOT NULL,
  `Status` tinyint NOT NULL DEFAULT '0',
  `Nickname` varchar(100) COLLATE utf8mb4_unicode_ci DEFAULT NULL,
  `CreatedAt` datetime NOT NULL DEFAULT (utc_timestamp())
) ;

--
-- Đang đổ dữ liệu cho bảng `friends`
--

INSERT INTO `friends` (`UserId`, `FriendId`, `Status`, `Nickname`, `CreatedAt`) VALUES
(1, 4, 1, NULL, '2026-11-16 04:32:52'),
(1, 8, 0, NULL, '2026-11-16 04:32:53'),
(1, 15, 1, NULL, '2026-11-16 04:33:02'),
(1, 20, 0, NULL, '2026-11-16 04:33:03'),
(4, 1, 1, NULL, '2026-11-16 04:36:26'),
(4, 2, 0, NULL, '2026-11-13 14:32:21'),
(4, 5, 0, NULL, '2026-11-13 14:32:23'),
(4, 8, 1, NULL, '2026-11-09 01:16:25'),
(4, 9, 0, NULL, '2026-11-13 14:32:24'),
(4, 11, 0, NULL, '2026-11-13 14:32:24'),
(4, 13, 0, NULL, '2026-11-13 14:32:25'),
(4, 15, 1, 'Nghĩa', '2026-11-09 01:41:02'),
(4, 16, 0, NULL, '2026-11-13 14:32:26'),
(4, 18, 0, NULL, '2026-11-14 15:18:22'),
(4, 20, 1, NULL, '2026-11-10 07:43:38'),
(8, 4, 1, NULL, '2026-11-09 01:18:30'),
(15, 1, 1, NULL, '2026-11-16 04:33:16'),
(15, 4, 1, 'Nghĩa Chần', '2026-11-09 01:40:53'),
(20, 4, 1, NULL, '2026-11-10 07:43:28');

-- --------------------------------------------------------

--
-- Cấu trúc bảng cho bảng `groupjoinrequests`
--

CREATE TABLE `groupjoinrequests` (
  `Id` int NOT NULL,
  `GroupId` int NOT NULL,
  `UserId` int NOT NULL,
  `RequestedBy` int NOT NULL,
  `Status` tinyint NOT NULL DEFAULT '0',
  `CreatedAt` datetime NOT NULL DEFAULT CURRENT_TIMESTAMP
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;

-- --------------------------------------------------------

--
-- Cấu trúc bảng cho bảng `groupmembers`
--

CREATE TABLE `groupmembers` (
  `GroupId` int NOT NULL,
  `UserId` int NOT NULL,
  `Role` tinyint NOT NULL DEFAULT '0',
  `JoinedAt` datetime NOT NULL DEFAULT (utc_timestamp()),
  `LastReadMessageId` bigint NOT NULL DEFAULT '0'
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

--
-- Đang đổ dữ liệu cho bảng `groupmembers`
--

INSERT INTO `groupmembers` (`GroupId`, `UserId`, `Role`, `JoinedAt`, `LastReadMessageId`) VALUES
(1, 1, 0, '2026-11-16 04:36:36', 69),
(1, 4, 0, '2026-11-16 04:29:16', 76),
(1, 8, 0, '2026-11-16 04:29:16', 69),
(1, 15, 0, '2026-11-16 04:29:16', 75),
(1, 20, 0, '2026-11-16 04:29:16', 69);

-- --------------------------------------------------------

--
-- Cấu trúc bảng cho bảng `groups`
--

CREATE TABLE `groups` (
  `Id` int NOT NULL,
  `Name` varchar(100) COLLATE utf8mb4_unicode_ci NOT NULL,
  `AvatarPath` varchar(260) COLLATE utf8mb4_unicode_ci DEFAULT NULL,
  `OwnerId` int NOT NULL,
  `IsDisbanded` tinyint NOT NULL DEFAULT '0',
  `CreatedAt` datetime NOT NULL DEFAULT (utc_timestamp()),
  `RequireApproval` tinyint NOT NULL DEFAULT '0'
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

--
-- Đang đổ dữ liệu cho bảng `groups`
--

INSERT INTO `groups` (`Id`, `Name`, `AvatarPath`, `OwnerId`, `IsDisbanded`, `CreatedAt`, `RequireApproval`) VALUES
(1, 'Nhóm chat đầu tiên', NULL, 4, 0, '2026-11-16 04:29:16', 1);

-- --------------------------------------------------------

--
-- Cấu trúc bảng cho bảng `messagedeletions`
--

CREATE TABLE `messagedeletions` (
  `MessageId` bigint NOT NULL,
  `UserId` int NOT NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

--
-- Đang đổ dữ liệu cho bảng `messagedeletions`
--

INSERT INTO `messagedeletions` (`MessageId`, `UserId`) VALUES
(14, 4);

-- --------------------------------------------------------

--
-- Cấu trúc bảng cho bảng `messagereactions`
--

CREATE TABLE `messagereactions` (
  `MessageId` bigint NOT NULL,
  `UserId` int NOT NULL,
  `ReactionType` varchar(20) COLLATE utf8mb4_unicode_ci NOT NULL,
  `CreatedAt` datetime NOT NULL DEFAULT (utc_timestamp()),
  `Reaction` varchar(16) COLLATE utf8mb4_unicode_ci NOT NULL DEFAULT 'Like'
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

--
-- Đang đổ dữ liệu cho bảng `messagereactions`
--

INSERT INTO `messagereactions` (`MessageId`, `UserId`, `ReactionType`, `CreatedAt`, `Reaction`) VALUES
(1, 4, '2', '2026-11-13 08:26:34', 'Like'),
(13, 4, '2', '2026-11-13 08:20:07', 'Like'),
(21, 4, '2', '2026-11-13 08:35:13', 'Like'),
(28, 4, '2', '2026-11-13 14:32:07', 'Like'),
(33, 4, '3', '2026-11-14 14:42:31', 'Haha'),
(34, 15, '2', '2026-11-14 14:06:49', 'Like'),
(44, 15, '2', '2026-11-14 14:49:27', 'Heart'),
(45, 4, '2', '2026-11-14 15:03:30', 'Heart');

-- --------------------------------------------------------

--
-- Cấu trúc bảng cho bảng `messages`
--

CREATE TABLE `messages` (
  `Id` bigint NOT NULL,
  `SenderId` int NOT NULL,
  `ReceiverId` int DEFAULT NULL,
  `GroupId` int DEFAULT NULL,
  `MessageType` tinyint NOT NULL DEFAULT '0',
  `Content` text COLLATE utf8mb4_unicode_ci,
  `FilePath` varchar(260) COLLATE utf8mb4_unicode_ci DEFAULT NULL,
  `FileName` varchar(260) COLLATE utf8mb4_unicode_ci DEFAULT NULL,
  `FileSize` bigint DEFAULT NULL,
  `Status` tinyint NOT NULL DEFAULT '0',
  `IsRecalled` tinyint NOT NULL DEFAULT '0',
  `SentAt` datetime(3) NOT NULL DEFAULT (utc_timestamp(3))
) ;

--
-- Đang đổ dữ liệu cho bảng `messages`
--

INSERT INTO `messages` (`Id`, `SenderId`, `ReceiverId`, `GroupId`, `MessageType`, `Content`, `FilePath`, `FileName`, `FileSize`, `Status`, `IsRecalled`, `SentAt`) VALUES
(1, 8, 4, NULL, 0, 'hello', NULL, NULL, NULL, 2, 0, '2026-11-09 01:18:38.319'),
(2, 4, 8, NULL, 0, 'ơi', NULL, NULL, NULL, 2, 0, '2026-11-09 01:19:20.337'),
(3, 4, 8, NULL, 0, '👍', NULL, NULL, NULL, 2, 0, '2026-11-09 01:28:35.862'),
(4, 4, 8, NULL, 0, '👍', NULL, NULL, NULL, 2, 0, '2026-11-09 01:28:36.712'),
(5, 4, 8, NULL, 0, '👍', NULL, NULL, NULL, 2, 0, '2026-11-09 01:28:37.312'),
(6, 4, 8, NULL, 0, '👍', NULL, NULL, NULL, 2, 0, '2026-11-09 01:28:37.533'),
(7, 15, 4, NULL, 0, 'eeee', NULL, NULL, NULL, 2, 0, '2026-11-09 01:41:17.760'),
(8, 15, 4, NULL, 0, 'ok nhó', NULL, NULL, NULL, 2, 0, '2026-11-09 01:41:20.593'),
(9, 4, 15, NULL, 0, '👍', NULL, NULL, NULL, 2, 0, '2026-11-09 01:41:32.337'),
(10, 4, 15, NULL, 0, '👍', NULL, NULL, NULL, 2, 0, '2026-11-09 01:41:32.686'),
(11, 4, 15, NULL, 0, '👍', NULL, NULL, NULL, 2, 0, '2026-11-09 01:41:32.922'),
(12, 4, 15, NULL, 0, '👍', NULL, NULL, NULL, 2, 0, '2026-11-09 01:41:33.184'),
(13, 15, 4, NULL, 0, 'ok', NULL, NULL, NULL, 2, 0, '2026-11-09 01:41:47.884'),
(14, 8, 4, NULL, 0, 'ok', NULL, NULL, NULL, 2, 0, '2026-11-10 07:21:22.083'),
(15, 4, 15, NULL, 0, '***', NULL, NULL, NULL, 2, 0, '2026-11-10 07:30:34.797'),
(16, 4, 8, NULL, 0, 'kkkkkkkkkkkkk', NULL, NULL, NULL, 0, 1, '2026-11-10 07:41:53.861'),
(17, 4, 15, NULL, 0, 'lonnn', NULL, NULL, NULL, 2, 0, '2026-11-10 07:42:08.345'),
(18, 4, 15, NULL, 0, '***', NULL, NULL, NULL, 2, 0, '2026-11-10 07:42:14.822'),
(19, 4, 20, NULL, 0, 'xin chaod', NULL, NULL, NULL, 1, 0, '2026-11-10 07:43:52.271'),
(20, 4, 20, NULL, 0, 'xin chào', NULL, NULL, NULL, 1, 0, '2026-11-10 07:43:58.719'),
(21, 15, 4, NULL, 0, 'lllllllllllllllll', NULL, NULL, NULL, 2, 0, '2026-11-10 08:12:03.670'),
(22, 15, 4, NULL, 0, 'llllllllllll', NULL, NULL, NULL, 2, 0, '2026-11-10 08:12:05.441'),
(23, 15, 4, NULL, 0, 'lll', NULL, NULL, NULL, 2, 0, '2026-11-10 08:12:14.361'),
(24, 4, 15, NULL, 0, '💖', NULL, NULL, NULL, 2, 0, '2026-11-13 07:30:15.908'),
(25, 4, 8, NULL, 0, 'ê', NULL, NULL, NULL, 0, 0, '2026-11-13 07:31:30.101'),
(26, 4, 15, NULL, 0, '👍', NULL, NULL, NULL, 2, 0, '2026-11-13 07:38:54.353'),
(27, 4, 15, NULL, 0, '👍', NULL, NULL, NULL, 2, 0, '2026-11-13 07:38:55.067'),
(28, 4, 15, NULL, 0, '🎉', NULL, NULL, NULL, 2, 0, '2026-11-13 07:39:02.610'),
(29, 4, 8, NULL, 0, '👍', NULL, NULL, NULL, 0, 1, '2026-11-13 08:11:17.350'),
(30, 4, 15, NULL, 0, '🙂🙂🙂🙂🙂', NULL, NULL, NULL, 2, 0, '2026-11-13 14:34:37.007'),
(31, 4, 8, NULL, 0, 'hello', NULL, NULL, NULL, 0, 0, '2026-11-14 14:03:35.130'),
(32, 4, 8, NULL, 0, 'what are you', NULL, NULL, NULL, 0, 0, '2026-11-14 14:04:51.287'),
(33, 15, 4, NULL, 0, 'hello', NULL, NULL, NULL, 2, 0, '2026-11-14 14:05:48.281'),
(34, 4, 15, NULL, 0, 'How are you today?', NULL, NULL, NULL, 2, 0, '2026-11-14 14:06:28.295'),
(35, 4, 15, NULL, 0, '👍', NULL, NULL, NULL, 2, 0, '2026-11-14 14:13:49.144'),
(36, 4, 15, NULL, 0, 'ok', NULL, NULL, NULL, 2, 0, '2026-11-14 14:17:06.284'),
(37, 4, 8, NULL, 0, '\"Hi everyone, my name is Minh. I live in Da Nang, a beautiful coastal city in Vietnam. In my free time, I enjoy reading books, drinking coffee with friends, and practicing English. I\'m excited to be here and look forward to learning with you all!\"', NULL, NULL, NULL, 0, 0, '2026-11-14 14:17:52.073'),
(38, 4, 20, NULL, 0, '\"Hi everyone, my name is Minh. I live in Da Nang, a beautiful coastal city in Vietnam. In my free time, I enjoy reading books, drinking coffee with friends, and practicing English. I\'m excited to be here and look forward to learning with you all!\"', NULL, NULL, NULL, 0, 0, '2026-11-14 14:18:36.819'),
(39, 15, 4, NULL, 0, '\"Hi everyone, my name is Minh. I live in Da Nang, a beautiful coastal city in Vietnam. In my free time, I enjoy reading books, drinking coffee with friends, and practicing English. I\'m excited to be here and look forward to learning with you all!\"', NULL, NULL, NULL, 2, 0, '2026-11-14 14:18:49.024'),
(40, 15, 4, NULL, 0, '\"Hi everyone, my name is Minh. I live in Da Nang, a beautiful coastal city in Vietnam. In my free time, I enjoy reading books, drinking coffee with friends, and practicing English. I\'m excited to be here and look forward to learning with you all!\"', NULL, NULL, NULL, 2, 0, '2026-11-14 14:43:18.289'),
(41, 4, 15, NULL, 0, 'ê', NULL, NULL, NULL, 2, 0, '2026-11-14 14:46:16.923'),
(42, 15, 4, NULL, 0, 'eee', NULL, NULL, NULL, 2, 0, '2026-11-14 14:46:37.525'),
(43, 15, 4, NULL, 0, '\"Bonjour à tous, je m\'appelle Minh. J\'habite à Da Nang, une magnifique ville côtière au Vietnam. Pendant mon temps libre, j\'aime lire des livres, prendre un café avec des amis et pratiquer le français. Je suis ravi d\'être ici et j\'ai hâte d\'apprendre avec vous tous !\"', NULL, NULL, NULL, 2, 0, '2026-11-14 14:47:17.047'),
(44, 4, 15, NULL, 0, '\"안녕하세요 여러분, 제 이름은 민입니다. 저는 베트남의 아름다운 해안 도시인 다낭에 살고 있습니다. 여가 시간에는 책을 읽고, 친구들과 커피를 마시며, 한국어를 연습하는 것을 좋아합니다. 여기 오게 되어 정말 기쁘고 여러분 모두와 함께 배우기를 기대합니다!\"', NULL, NULL, NULL, 2, 0, '2026-11-14 14:47:42.143'),
(45, 15, 4, NULL, 0, 'xin chào', NULL, NULL, NULL, 2, 0, '2026-11-14 14:49:34.083'),
(46, 4, 15, NULL, 0, 'bạn có khoẻ kh', NULL, NULL, NULL, 2, 0, '2026-11-14 14:49:48.563'),
(47, 4, 15, NULL, 0, 'how are you', NULL, NULL, NULL, 2, 0, '2026-11-14 14:49:54.020'),
(48, 15, 4, NULL, 0, 'how are you', NULL, NULL, NULL, 2, 0, '2026-11-14 14:50:20.852'),
(49, 15, 4, NULL, 0, 'bạn khoả kh', NULL, NULL, NULL, 2, 0, '2026-11-14 14:50:24.586'),
(50, 4, 15, NULL, 3, '{\"FileId\":1,\"Name\":\"rvtool247.py\",\"Size\":628866,\"Mime\":\"application/octet-stream\",\"IsImage\":false,\"Width\":0,\"Height\":0}', NULL, NULL, NULL, 2, 0, '2026-11-14 15:05:26.274'),
(51, 4, 15, NULL, 2, '{\"FileId\":2,\"Name\":\"Screenshot 2026-11-14 213852.png\",\"Size\":63148,\"Mime\":\"image/png\",\"IsImage\":true,\"Width\":513,\"Height\":345}', NULL, NULL, NULL, 2, 0, '2026-11-14 15:05:48.085'),
(52, 15, 4, NULL, 0, 'hello', NULL, NULL, NULL, 2, 0, '2026-11-14 15:07:25.661'),
(53, 4, 15, NULL, 0, 'ok', NULL, NULL, NULL, 2, 0, '2026-11-14 15:07:49.632'),
(54, 15, 4, NULL, 0, '\"안녕하세요 여러분, 제 이름은 민입니다. 저는 베트남의 아름다운 해안 도시인 다낭에 살고 있습니다. 여가 시간에는 책을 읽고, 친구들과 커피를 마시며, 한국어를 연습하는 것을 좋아합니다. 여기 오게 되어 정말 기쁘고 여러분 모두와 함께 배우기를 기대합니다!\"', NULL, NULL, NULL, 2, 0, '2026-11-14 15:08:02.483'),
(55, 4, 20, NULL, 0, 'hello', NULL, NULL, NULL, 0, 0, '2026-11-14 15:11:47.719'),
(56, 15, 4, NULL, 0, 'hello', NULL, NULL, NULL, 2, 0, '2026-11-14 15:12:01.664'),
(57, 4, 15, NULL, 2, '{\"FileId\":3,\"Name\":\"Screenshot 2026-11-14 211400.png\",\"Size\":9330,\"Mime\":\"image/png\",\"IsImage\":true,\"Width\":252,\"Height\":166}', NULL, NULL, NULL, 2, 0, '2026-11-14 15:12:25.381'),
(58, 4, 15, NULL, 3, '{\"FileId\":4,\"Name\":\"ChatSystem.zip\",\"Size\":161032,\"Mime\":\"application/zip\",\"IsImage\":false,\"Width\":0,\"Height\":0}', NULL, NULL, NULL, 2, 0, '2026-11-14 15:12:35.154'),
(59, 15, 4, NULL, 0, '***', NULL, NULL, NULL, 2, 0, '2026-11-14 15:12:52.641'),
(60, 15, 4, NULL, 0, '\"Hallo zusammen, mein Name ist Minh. Ich lebe in Da Nang, einer wunderschönen Küstenstadt in Vietnam. In meiner Freizeit lese ich gerne Bücher, trinke Kaffee mit Freunden und übe Deutsch. Ich freue mich sehr, hier zu sein und gemeinsam mit euch allen zu lernen!\"', NULL, NULL, NULL, 2, 0, '2026-11-14 15:16:11.394'),
(61, 15, 4, NULL, 0, '\"ช่วงสุดสัปดาห์ที่ผ่านมา ฉันได้ไปเที่ยวที่ตลาดกลางคืนและลองชิมอาหารท้องถิ่นหลายอย่าง อาหารที่นี่อร่อยมาก โดยเฉพาะผัดไทยและข้าวเหนียวมะม่วง บรรยากาศก็คึกคักและผู้คนใจดีมาก ฉันหวังว่าจะได้กลับมาเที่ยวที่นี่อีกครั้งในเร็วๆ นี้\"', NULL, NULL, NULL, 2, 0, '2026-11-14 15:17:23.445'),
(62, 15, 4, NULL, 0, 'kkkkkkkkkkkk', NULL, NULL, NULL, 2, 0, '2026-11-14 15:19:23.895'),
(63, 15, 4, NULL, 0, '\"ช่วงสุดสัปดาห์ที่ผ่านมา ฉันได้ไปเที่ยวที่ตลาดกลางคืนและลองชิมอาหารท้องถิ่นหลายอย่าง อาหารที่นี่อร่อยมาก โดยเฉพาะผัดไทยและข้าวเหนียวมะม่วง บรรยากาศก็คึกคักและผู้คนใจดีมาก ฉันหวังว่าจะได้กลับมาเที่ยวที่นี่อีกครั้งในเร็วๆ นี้\"', NULL, NULL, NULL, 2, 0, '2026-11-14 15:19:25.924'),
(64, 4, 15, NULL, 0, '\"Hallo zusammen, mein Name ist Minh. Ich lebe in Da Nang, einer wunderschönen Küstenstadt in Vietnam. In meiner Freizeit lese ich gerne Bücher, trinke Kaffee mit Freunden und übe Deutsch. Ich freue mich sehr, hier zu sein und gemeinsam mit euch allen zu lernen!\"', NULL, NULL, NULL, 2, 0, '2026-11-14 15:19:39.118'),
(65, 4, 15, NULL, 0, '\"Hallo zusammen, mein Name ist Minh. Ich lebe in Da Nang, einer wunderschönen Küstenstadt in Vietnam. In meiner Freizeit lese ich gerne Bücher, trinke Kaffee mit Freunden und übe Deutsch. Ich freue mich sehr, hier zu sein und gemeinsam mit euch allen zu lernen!\"', NULL, NULL, NULL, 2, 0, '2026-11-14 15:20:09.096'),
(66, 4, 15, NULL, 3, '{\"FileId\":5,\"Name\":\"rvtool247.py\",\"Size\":628866,\"Mime\":\"application/octet-stream\",\"IsImage\":false,\"Width\":0,\"Height\":0}', NULL, NULL, NULL, 2, 0, '2026-11-14 15:20:19.977'),
(67, 4, NULL, 1, 0, 'hello', NULL, NULL, NULL, 0, 0, '2026-11-16 04:29:28.178'),
(68, 4, NULL, 1, 0, 'chào ae nhé', NULL, NULL, NULL, 0, 0, '2026-11-16 04:29:35.959'),
(69, 15, NULL, 1, 0, 'uh', NULL, NULL, NULL, 0, 0, '2026-11-16 04:30:05.731'),
(70, 4, 15, NULL, 3, '{\"FileId\":6,\"Name\":\"MTool-Max_2.6.9_Crack_sign.apk\",\"Size\":13516767,\"Mime\":\"application/octet-stream\",\"IsImage\":false,\"Width\":0,\"Height\":0}', NULL, NULL, NULL, 2, 0, '2026-11-16 13:19:52.310'),
(71, 4, NULL, 1, 0, 'eeeeeeee', NULL, NULL, NULL, 0, 0, '2026-11-17 01:32:21.175'),
(72, 4, NULL, 1, 3, '{\"FileId\":7,\"Name\":\"ChatSystem.zip\",\"Size\":190981,\"Mime\":\"application/zip\",\"IsImage\":false,\"Width\":0,\"Height\":0}', NULL, NULL, NULL, 0, 0, '2026-11-17 01:32:38.659'),
(73, 15, NULL, 1, 0, '👍', NULL, NULL, NULL, 0, 0, '2026-11-17 01:33:20.630'),
(74, 15, 4, NULL, 0, 'Homework:', NULL, NULL, NULL, 2, 0, '2026-11-17 01:34:32.209'),
(75, 4, NULL, 1, 0, 'Homework:', NULL, NULL, NULL, 0, 0, '2026-11-17 01:34:50.271'),
(76, 15, NULL, 1, 0, '\"ช่วงสุดสัปดาห์ที่ผ่านมา ฉันได้ไปเที่ยวที่ตลาดกลางคืนและลองชิมอาหารท้องถิ่นหลายอย่าง อาหารที่นี่อร่อยมาก โดยเฉพาะผัดไทยและข้าวเหนียวมะม่วง บรรยากาศก็คึกคักและผู้คนใจดีมาก ฉันหวังว่าจะได้กลับมาเที่ยวที่นี่อีกครั้งในเร็วๆ นี้\"', NULL, NULL, NULL, 0, 0, '2026-11-17 01:35:31.939'),
(77, 4, 1, NULL, 0, 'helu', NULL, NULL, NULL, 0, 0, '2026-11-17 01:35:46.505');

-- --------------------------------------------------------

--
-- Cấu trúc bảng cho bảng `messagetranslations`
--

CREATE TABLE `messagetranslations` (
  `MessageId` bigint NOT NULL,
  `TargetLang` varchar(10) COLLATE utf8mb4_unicode_ci NOT NULL,
  `TranslatedText` text COLLATE utf8mb4_unicode_ci NOT NULL,
  `CreatedAt` datetime NOT NULL DEFAULT (utc_timestamp())
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- --------------------------------------------------------

--
-- Cấu trúc bảng cho bảng `systemlogs`
--

CREATE TABLE `systemlogs` (
  `Id` bigint NOT NULL,
  `Level` varchar(15) COLLATE utf8mb4_unicode_ci NOT NULL,
  `Message` varchar(1000) COLLATE utf8mb4_unicode_ci NOT NULL,
  `UserId` int DEFAULT NULL,
  `ClientIp` varchar(45) COLLATE utf8mb4_unicode_ci DEFAULT NULL,
  `CreatedAt` datetime(3) NOT NULL DEFAULT (utc_timestamp(3))
) ;

--
-- Đang đổ dữ liệu cho bảng `systemlogs`
--

INSERT INTO `systemlogs` (`Id`, `Level`, `Message`, `UserId`, `ClientIp`, `CreatedAt`) VALUES
(1, 'SOCKET_EVENT', 'Server lắng nghe tại 0.0.0.0:9000', NULL, NULL, '2026-11-10 07:28:17.539'),
(2, 'SOCKET_EVENT', 'Client kết nối: 127.0.0.1:61408', NULL, NULL, '2026-11-10 07:29:02.970'),
(3, 'INFO', 'nghia đăng nhập từ 127.0.0.1', NULL, NULL, '2026-11-10 07:29:03.040'),
(4, 'INFO', 'Admin gửi thông báo toàn hệ thống tới 1 người dùng.', NULL, NULL, '2026-11-10 07:29:41.630'),
(5, 'INFO', 'Admin gửi thông báo toàn hệ thống tới 1 người dùng.', NULL, NULL, '2026-11-10 07:30:00.194'),
(6, 'INFO', 'Admin thêm từ cấm: \"lon\".', NULL, NULL, '2026-11-10 07:30:25.672'),
(7, 'SOCKET_EVENT', 'Client kết nối: 127.0.0.1:62737', NULL, NULL, '2026-11-10 07:43:09.668'),
(8, 'WARN', 'Đăng nhập thất bại \'bia1\' từ 127.0.0.1 (lần 1).', NULL, NULL, '2026-11-10 07:43:09.687'),
(9, 'INFO', 'Đăng ký tài khoản mới: bia1 (Id=20) từ 127.0.0.1', NULL, NULL, '2026-11-10 07:43:15.539'),
(10, 'INFO', 'bia1 đăng nhập từ 127.0.0.1', NULL, NULL, '2026-11-10 07:43:18.240'),
(11, 'INFO', 'bia1 gửi lời mời kết bạn tới user #4.', NULL, NULL, '2026-11-10 07:43:28.109'),
(12, 'INFO', 'nghia chấp nhận lời mời của user #20.', NULL, NULL, '2026-11-10 07:43:38.347'),
(13, 'SOCKET_EVENT', 'Server lắng nghe tại 0.0.0.0:9000', NULL, NULL, '2026-11-10 07:45:36.495'),
(14, 'SOCKET_EVENT', 'Client kết nối: 127.0.0.1:62779', NULL, NULL, '2026-11-10 07:45:46.070'),
(15, 'INFO', 'bia đăng nhập từ 127.0.0.1', NULL, NULL, '2026-11-10 07:45:46.121'),
(16, 'SOCKET_EVENT', 'Client kết nối: 127.0.0.1:62783', NULL, NULL, '2026-11-10 07:45:57.761'),
(17, 'INFO', 'nghia đăng nhập từ 127.0.0.1', NULL, NULL, '2026-11-10 07:45:57.804'),
(18, 'WARN', 'Admin đã khóa tài khoản nghia.', NULL, NULL, '2026-11-10 08:11:02.717'),
(19, 'SOCKET_EVENT', 'Client ngắt kết nối: nghia@127.0.0.1:62783', NULL, NULL, '2026-11-10 08:11:02.723'),
(20, 'INFO', 'nghia đã offline.', NULL, NULL, '2026-11-10 08:11:02.730'),
(21, 'SOCKET_EVENT', 'Client kết nối: 127.0.0.1:62124', NULL, NULL, '2026-11-10 08:11:16.376'),
(22, 'WARN', 'Tài khoản bị khóa cố đăng nhập: nghia', NULL, NULL, '2026-11-10 08:11:16.379'),
(23, 'INFO', 'Admin đã mở khóa tài khoản nghia.', NULL, NULL, '2026-11-10 08:11:22.926'),
(24, 'INFO', 'nghia đăng nhập từ 127.0.0.1', NULL, NULL, '2026-11-10 08:11:26.088'),
(25, 'SOCKET_EVENT', 'Client ngắt kết nối: nghia@127.0.0.1:62124', NULL, NULL, '2026-11-10 08:24:17.213'),
(26, 'SOCKET_EVENT', 'Server đã dừng.', NULL, NULL, '2026-11-10 08:24:17.214'),
(27, 'SOCKET_EVENT', 'Client ngắt kết nối: bia@127.0.0.1:62779', NULL, NULL, '2026-11-10 08:24:17.214'),
(28, 'INFO', 'bia đã offline.', NULL, NULL, '2026-11-10 08:24:17.255'),
(29, 'INFO', 'nghia đã offline.', NULL, NULL, '2026-11-10 08:24:17.255'),
(30, 'SOCKET_EVENT', 'Server lắng nghe tại 0.0.0.0:9000', NULL, NULL, '2026-11-13 07:29:10.397'),
(31, 'SOCKET_EVENT', 'Client kết nối: 127.0.0.1:54592', NULL, NULL, '2026-11-13 07:30:06.073'),
(32, 'INFO', 'nghia đăng nhập từ 127.0.0.1', NULL, NULL, '2026-11-13 07:30:06.139'),
(33, 'ERROR', '[nghia@127.0.0.1:54592] Handler 0x0014 loi: MySqlConnector.MySqlException (0x80004005): Unknown column \'Reaction\' in \'field list\'\r\n   at MySqlConnector.Core.ServerSession.ReceiveReplyAsync(IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/Core/ServerSession.cs:line 1185\r\n   at MySqlConnector.Core.ResultSet.ReadResultSetHeaderAsync(IOBehavior ioBehavior) in /_/src/MySqlConnector/Core/ResultSet.cs:line 37\r\n   at MySqlConnector.MySqlDataReader.ActivateResultSet(CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 133\r\n   at MySqlConnector.MySqlDataReader.InitAsync(CommandListPosition commandListPosition, ICommandPayloadCreator payloadCreator, IDictionary`2 cachedProcedures, IMySqlCommand command, CommandBehavior behavior, Activity activity, IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 489\r\n   at MySqlConnector.Core.CommandExecutor.ExecuteReaderAsync(CommandLi', NULL, NULL, '2026-11-13 07:30:07.634'),
(34, 'ERROR', '[nghia@127.0.0.1:54592] Handler 0x0014 loi: MySqlConnector.MySqlException (0x80004005): Unknown column \'Reaction\' in \'field list\'\r\n   at MySqlConnector.Core.ServerSession.ReceiveReplyAsync(IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/Core/ServerSession.cs:line 1185\r\n   at MySqlConnector.Core.ResultSet.ReadResultSetHeaderAsync(IOBehavior ioBehavior) in /_/src/MySqlConnector/Core/ResultSet.cs:line 37\r\n   at MySqlConnector.MySqlDataReader.ActivateResultSet(CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 133\r\n   at MySqlConnector.MySqlDataReader.InitAsync(CommandListPosition commandListPosition, ICommandPayloadCreator payloadCreator, IDictionary`2 cachedProcedures, IMySqlCommand command, CommandBehavior behavior, Activity activity, IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 489\r\n   at MySqlConnector.Core.CommandExecutor.ExecuteReaderAsync(CommandLi', NULL, NULL, '2026-11-13 07:30:09.064'),
(35, 'ERROR', '[nghia@127.0.0.1:54592] Handler 0x0014 loi: MySqlConnector.MySqlException (0x80004005): Unknown column \'Reaction\' in \'field list\'\r\n   at MySqlConnector.Core.ServerSession.ReceiveReplyAsync(IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/Core/ServerSession.cs:line 1185\r\n   at MySqlConnector.Core.ResultSet.ReadResultSetHeaderAsync(IOBehavior ioBehavior) in /_/src/MySqlConnector/Core/ResultSet.cs:line 37\r\n   at MySqlConnector.MySqlDataReader.ActivateResultSet(CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 133\r\n   at MySqlConnector.MySqlDataReader.InitAsync(CommandListPosition commandListPosition, ICommandPayloadCreator payloadCreator, IDictionary`2 cachedProcedures, IMySqlCommand command, CommandBehavior behavior, Activity activity, IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 489\r\n   at MySqlConnector.Core.CommandExecutor.ExecuteReaderAsync(CommandLi', NULL, NULL, '2026-11-13 07:30:17.044'),
(36, 'ERROR', '[nghia@127.0.0.1:54592] Handler 0x0014 loi: MySqlConnector.MySqlException (0x80004005): Unknown column \'Reaction\' in \'field list\'\r\n   at MySqlConnector.Core.ServerSession.ReceiveReplyAsync(IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/Core/ServerSession.cs:line 1185\r\n   at MySqlConnector.Core.ResultSet.ReadResultSetHeaderAsync(IOBehavior ioBehavior) in /_/src/MySqlConnector/Core/ResultSet.cs:line 37\r\n   at MySqlConnector.MySqlDataReader.ActivateResultSet(CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 133\r\n   at MySqlConnector.MySqlDataReader.InitAsync(CommandListPosition commandListPosition, ICommandPayloadCreator payloadCreator, IDictionary`2 cachedProcedures, IMySqlCommand command, CommandBehavior behavior, Activity activity, IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 489\r\n   at MySqlConnector.Core.CommandExecutor.ExecuteReaderAsync(CommandLi', NULL, NULL, '2026-11-13 07:30:17.661'),
(37, 'ERROR', '[nghia@127.0.0.1:54592] Handler 0x0014 loi: MySqlConnector.MySqlException (0x80004005): Unknown column \'Reaction\' in \'field list\'\r\n   at MySqlConnector.Core.ServerSession.ReceiveReplyAsync(IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/Core/ServerSession.cs:line 1185\r\n   at MySqlConnector.Core.ResultSet.ReadResultSetHeaderAsync(IOBehavior ioBehavior) in /_/src/MySqlConnector/Core/ResultSet.cs:line 37\r\n   at MySqlConnector.MySqlDataReader.ActivateResultSet(CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 133\r\n   at MySqlConnector.MySqlDataReader.InitAsync(CommandListPosition commandListPosition, ICommandPayloadCreator payloadCreator, IDictionary`2 cachedProcedures, IMySqlCommand command, CommandBehavior behavior, Activity activity, IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 489\r\n   at MySqlConnector.Core.CommandExecutor.ExecuteReaderAsync(CommandLi', NULL, NULL, '2026-11-13 07:30:18.747'),
(38, 'ERROR', '[nghia@127.0.0.1:54592] Handler 0x0014 loi: MySqlConnector.MySqlException (0x80004005): Unknown column \'Reaction\' in \'field list\'\r\n   at MySqlConnector.Core.ServerSession.ReceiveReplyAsync(IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/Core/ServerSession.cs:line 1185\r\n   at MySqlConnector.Core.ResultSet.ReadResultSetHeaderAsync(IOBehavior ioBehavior) in /_/src/MySqlConnector/Core/ResultSet.cs:line 37\r\n   at MySqlConnector.MySqlDataReader.ActivateResultSet(CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 133\r\n   at MySqlConnector.MySqlDataReader.InitAsync(CommandListPosition commandListPosition, ICommandPayloadCreator payloadCreator, IDictionary`2 cachedProcedures, IMySqlCommand command, CommandBehavior behavior, Activity activity, IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 489\r\n   at MySqlConnector.Core.CommandExecutor.ExecuteReaderAsync(CommandLi', NULL, NULL, '2026-11-13 07:30:19.269'),
(39, 'ERROR', '[nghia@127.0.0.1:54592] Handler 0x0014 loi: MySqlConnector.MySqlException (0x80004005): Unknown column \'Reaction\' in \'field list\'\r\n   at MySqlConnector.Core.ServerSession.ReceiveReplyAsync(IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/Core/ServerSession.cs:line 1185\r\n   at MySqlConnector.Core.ResultSet.ReadResultSetHeaderAsync(IOBehavior ioBehavior) in /_/src/MySqlConnector/Core/ResultSet.cs:line 37\r\n   at MySqlConnector.MySqlDataReader.ActivateResultSet(CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 133\r\n   at MySqlConnector.MySqlDataReader.InitAsync(CommandListPosition commandListPosition, ICommandPayloadCreator payloadCreator, IDictionary`2 cachedProcedures, IMySqlCommand command, CommandBehavior behavior, Activity activity, IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 489\r\n   at MySqlConnector.Core.CommandExecutor.ExecuteReaderAsync(CommandLi', NULL, NULL, '2026-11-13 07:30:19.794'),
(40, 'ERROR', '[nghia@127.0.0.1:54592] Handler 0x0014 loi: MySqlConnector.MySqlException (0x80004005): Unknown column \'Reaction\' in \'field list\'\r\n   at MySqlConnector.Core.ServerSession.ReceiveReplyAsync(IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/Core/ServerSession.cs:line 1185\r\n   at MySqlConnector.Core.ResultSet.ReadResultSetHeaderAsync(IOBehavior ioBehavior) in /_/src/MySqlConnector/Core/ResultSet.cs:line 37\r\n   at MySqlConnector.MySqlDataReader.ActivateResultSet(CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 133\r\n   at MySqlConnector.MySqlDataReader.InitAsync(CommandListPosition commandListPosition, ICommandPayloadCreator payloadCreator, IDictionary`2 cachedProcedures, IMySqlCommand command, CommandBehavior behavior, Activity activity, IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 489\r\n   at MySqlConnector.Core.CommandExecutor.ExecuteReaderAsync(CommandLi', NULL, NULL, '2026-11-13 07:30:20.940'),
(41, 'ERROR', '[nghia@127.0.0.1:54592] Handler 0x0014 loi: MySqlConnector.MySqlException (0x80004005): Unknown column \'Reaction\' in \'field list\'\r\n   at MySqlConnector.Core.ServerSession.ReceiveReplyAsync(IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/Core/ServerSession.cs:line 1185\r\n   at MySqlConnector.Core.ResultSet.ReadResultSetHeaderAsync(IOBehavior ioBehavior) in /_/src/MySqlConnector/Core/ResultSet.cs:line 37\r\n   at MySqlConnector.MySqlDataReader.ActivateResultSet(CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 133\r\n   at MySqlConnector.MySqlDataReader.InitAsync(CommandListPosition commandListPosition, ICommandPayloadCreator payloadCreator, IDictionary`2 cachedProcedures, IMySqlCommand command, CommandBehavior behavior, Activity activity, IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 489\r\n   at MySqlConnector.Core.CommandExecutor.ExecuteReaderAsync(CommandLi', NULL, NULL, '2026-11-13 07:30:21.621'),
(42, 'ERROR', '[nghia@127.0.0.1:54592] Handler 0x0014 loi: MySqlConnector.MySqlException (0x80004005): Unknown column \'Reaction\' in \'field list\'\r\n   at MySqlConnector.Core.ServerSession.ReceiveReplyAsync(IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/Core/ServerSession.cs:line 1185\r\n   at MySqlConnector.Core.ResultSet.ReadResultSetHeaderAsync(IOBehavior ioBehavior) in /_/src/MySqlConnector/Core/ResultSet.cs:line 37\r\n   at MySqlConnector.MySqlDataReader.ActivateResultSet(CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 133\r\n   at MySqlConnector.MySqlDataReader.InitAsync(CommandListPosition commandListPosition, ICommandPayloadCreator payloadCreator, IDictionary`2 cachedProcedures, IMySqlCommand command, CommandBehavior behavior, Activity activity, IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 489\r\n   at MySqlConnector.Core.CommandExecutor.ExecuteReaderAsync(CommandLi', NULL, NULL, '2026-11-13 07:30:22.690'),
(43, 'ERROR', '[nghia@127.0.0.1:54592] Handler 0x0014 loi: MySqlConnector.MySqlException (0x80004005): Unknown column \'Reaction\' in \'field list\'\r\n   at MySqlConnector.Core.ServerSession.ReceiveReplyAsync(IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/Core/ServerSession.cs:line 1185\r\n   at MySqlConnector.Core.ResultSet.ReadResultSetHeaderAsync(IOBehavior ioBehavior) in /_/src/MySqlConnector/Core/ResultSet.cs:line 37\r\n   at MySqlConnector.MySqlDataReader.ActivateResultSet(CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 133\r\n   at MySqlConnector.MySqlDataReader.InitAsync(CommandListPosition commandListPosition, ICommandPayloadCreator payloadCreator, IDictionary`2 cachedProcedures, IMySqlCommand command, CommandBehavior behavior, Activity activity, IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 489\r\n   at MySqlConnector.Core.CommandExecutor.ExecuteReaderAsync(CommandLi', NULL, NULL, '2026-11-13 07:30:23.318'),
(44, 'ERROR', '[nghia@127.0.0.1:54592] Handler 0x0014 loi: MySqlConnector.MySqlException (0x80004005): Unknown column \'Reaction\' in \'field list\'\r\n   at MySqlConnector.Core.ServerSession.ReceiveReplyAsync(IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/Core/ServerSession.cs:line 1185\r\n   at MySqlConnector.Core.ResultSet.ReadResultSetHeaderAsync(IOBehavior ioBehavior) in /_/src/MySqlConnector/Core/ResultSet.cs:line 37\r\n   at MySqlConnector.MySqlDataReader.ActivateResultSet(CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 133\r\n   at MySqlConnector.MySqlDataReader.InitAsync(CommandListPosition commandListPosition, ICommandPayloadCreator payloadCreator, IDictionary`2 cachedProcedures, IMySqlCommand command, CommandBehavior behavior, Activity activity, IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 489\r\n   at MySqlConnector.Core.CommandExecutor.ExecuteReaderAsync(CommandLi', NULL, NULL, '2026-11-13 07:30:50.312'),
(45, 'ERROR', '[nghia@127.0.0.1:54592] Handler 0x0014 loi: MySqlConnector.MySqlException (0x80004005): Unknown column \'Reaction\' in \'field list\'\r\n   at MySqlConnector.Core.ServerSession.ReceiveReplyAsync(IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/Core/ServerSession.cs:line 1185\r\n   at MySqlConnector.Core.ResultSet.ReadResultSetHeaderAsync(IOBehavior ioBehavior) in /_/src/MySqlConnector/Core/ResultSet.cs:line 37\r\n   at MySqlConnector.MySqlDataReader.ActivateResultSet(CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 133\r\n   at MySqlConnector.MySqlDataReader.InitAsync(CommandListPosition commandListPosition, ICommandPayloadCreator payloadCreator, IDictionary`2 cachedProcedures, IMySqlCommand command, CommandBehavior behavior, Activity activity, IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 489\r\n   at MySqlConnector.Core.CommandExecutor.ExecuteReaderAsync(CommandLi', NULL, NULL, '2026-11-13 07:30:50.879'),
(46, 'ERROR', '[nghia@127.0.0.1:54592] Handler 0x0014 loi: MySqlConnector.MySqlException (0x80004005): Unknown column \'Reaction\' in \'field list\'\r\n   at MySqlConnector.Core.ServerSession.ReceiveReplyAsync(IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/Core/ServerSession.cs:line 1185\r\n   at MySqlConnector.Core.ResultSet.ReadResultSetHeaderAsync(IOBehavior ioBehavior) in /_/src/MySqlConnector/Core/ResultSet.cs:line 37\r\n   at MySqlConnector.MySqlDataReader.ActivateResultSet(CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 133\r\n   at MySqlConnector.MySqlDataReader.InitAsync(CommandListPosition commandListPosition, ICommandPayloadCreator payloadCreator, IDictionary`2 cachedProcedures, IMySqlCommand command, CommandBehavior behavior, Activity activity, IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 489\r\n   at MySqlConnector.Core.CommandExecutor.ExecuteReaderAsync(CommandLi', NULL, NULL, '2026-11-13 07:30:51.315'),
(47, 'ERROR', '[nghia@127.0.0.1:54592] Handler 0x0014 loi: MySqlConnector.MySqlException (0x80004005): Unknown column \'Reaction\' in \'field list\'\r\n   at MySqlConnector.Core.ServerSession.ReceiveReplyAsync(IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/Core/ServerSession.cs:line 1185\r\n   at MySqlConnector.Core.ResultSet.ReadResultSetHeaderAsync(IOBehavior ioBehavior) in /_/src/MySqlConnector/Core/ResultSet.cs:line 37\r\n   at MySqlConnector.MySqlDataReader.ActivateResultSet(CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 133\r\n   at MySqlConnector.MySqlDataReader.InitAsync(CommandListPosition commandListPosition, ICommandPayloadCreator payloadCreator, IDictionary`2 cachedProcedures, IMySqlCommand command, CommandBehavior behavior, Activity activity, IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 489\r\n   at MySqlConnector.Core.CommandExecutor.ExecuteReaderAsync(CommandLi', NULL, NULL, '2026-11-13 07:31:25.071'),
(48, 'ERROR', '[nghia@127.0.0.1:54592] Handler 0x0014 loi: MySqlConnector.MySqlException (0x80004005): Unknown column \'Reaction\' in \'field list\'\r\n   at MySqlConnector.Core.ServerSession.ReceiveReplyAsync(IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/Core/ServerSession.cs:line 1185\r\n   at MySqlConnector.Core.ResultSet.ReadResultSetHeaderAsync(IOBehavior ioBehavior) in /_/src/MySqlConnector/Core/ResultSet.cs:line 37\r\n   at MySqlConnector.MySqlDataReader.ActivateResultSet(CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 133\r\n   at MySqlConnector.MySqlDataReader.InitAsync(CommandListPosition commandListPosition, ICommandPayloadCreator payloadCreator, IDictionary`2 cachedProcedures, IMySqlCommand command, CommandBehavior behavior, Activity activity, IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 489\r\n   at MySqlConnector.Core.CommandExecutor.ExecuteReaderAsync(CommandLi', NULL, NULL, '2026-11-13 07:31:25.869'),
(49, 'ERROR', '[nghia@127.0.0.1:54592] Handler 0x0014 loi: MySqlConnector.MySqlException (0x80004005): Unknown column \'Reaction\' in \'field list\'\r\n   at MySqlConnector.Core.ServerSession.ReceiveReplyAsync(IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/Core/ServerSession.cs:line 1185\r\n   at MySqlConnector.Core.ResultSet.ReadResultSetHeaderAsync(IOBehavior ioBehavior) in /_/src/MySqlConnector/Core/ResultSet.cs:line 37\r\n   at MySqlConnector.MySqlDataReader.ActivateResultSet(CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 133\r\n   at MySqlConnector.MySqlDataReader.InitAsync(CommandListPosition commandListPosition, ICommandPayloadCreator payloadCreator, IDictionary`2 cachedProcedures, IMySqlCommand command, CommandBehavior behavior, Activity activity, IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 489\r\n   at MySqlConnector.Core.CommandExecutor.ExecuteReaderAsync(CommandLi', NULL, NULL, '2026-11-13 07:31:26.782'),
(50, 'ERROR', '[nghia@127.0.0.1:54592] Handler 0x0014 loi: MySqlConnector.MySqlException (0x80004005): Unknown column \'Reaction\' in \'field list\'\r\n   at MySqlConnector.Core.ServerSession.ReceiveReplyAsync(IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/Core/ServerSession.cs:line 1185\r\n   at MySqlConnector.Core.ResultSet.ReadResultSetHeaderAsync(IOBehavior ioBehavior) in /_/src/MySqlConnector/Core/ResultSet.cs:line 37\r\n   at MySqlConnector.MySqlDataReader.ActivateResultSet(CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 133\r\n   at MySqlConnector.MySqlDataReader.InitAsync(CommandListPosition commandListPosition, ICommandPayloadCreator payloadCreator, IDictionary`2 cachedProcedures, IMySqlCommand command, CommandBehavior behavior, Activity activity, IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 489\r\n   at MySqlConnector.Core.CommandExecutor.ExecuteReaderAsync(CommandLi', NULL, NULL, '2026-11-13 07:31:27.693'),
(51, 'SOCKET_EVENT', 'Server đã dừng.', NULL, NULL, '2026-11-13 07:33:59.170'),
(52, 'SOCKET_EVENT', 'Client ngắt kết nối: nghia@127.0.0.1:54592', NULL, NULL, '2026-11-13 07:33:59.208'),
(53, 'SOCKET_EVENT', 'Server lắng nghe tại 0.0.0.0:9000', NULL, NULL, '2026-11-13 07:34:18.528'),
(54, 'SOCKET_EVENT', 'Client kết nối: 127.0.0.1:65047', NULL, NULL, '2026-11-13 07:34:25.451'),
(55, 'INFO', 'nghia đăng nhập từ 127.0.0.1', NULL, NULL, '2026-11-13 07:34:25.492'),
(56, 'SOCKET_EVENT', 'Server đã dừng.', NULL, NULL, '2026-11-13 07:38:09.418'),
(57, 'SOCKET_EVENT', 'Client ngắt kết nối: nghia@127.0.0.1:65047', NULL, NULL, '2026-11-13 07:38:09.421'),
(58, 'SOCKET_EVENT', 'Server lắng nghe tại 0.0.0.0:9000', NULL, NULL, '2026-11-13 07:38:39.753'),
(59, 'SOCKET_EVENT', 'Client kết nối: 127.0.0.1:60904', NULL, NULL, '2026-11-13 07:38:42.351'),
(60, 'INFO', 'nghia đăng nhập từ 127.0.0.1', NULL, NULL, '2026-11-13 07:38:42.397'),
(61, 'SOCKET_EVENT', 'Server lắng nghe tại 0.0.0.0:9000', NULL, NULL, '2026-11-13 08:10:29.775'),
(62, 'SOCKET_EVENT', 'Client kết nối: 127.0.0.1:54557', NULL, NULL, '2026-11-13 08:11:00.275'),
(63, 'INFO', 'nghia đăng nhập từ 127.0.0.1', NULL, NULL, '2026-11-13 08:11:00.327'),
(64, 'INFO', 'nghia thu hồi tin nhắn #29.', NULL, NULL, '2026-11-13 08:11:24.983'),
(65, 'ERROR', '[nghia@127.0.0.1:54557] Handler 0x0012 loi: MySqlConnector.MySqlException (0x80004005): Field \'ReactionType\' doesn\'t have a default value\r\n   at MySqlConnector.Core.ServerSession.ReceiveReplyAsync(IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/Core/ServerSession.cs:line 1185\r\n   at MySqlConnector.Core.ResultSet.ReadResultSetHeaderAsync(IOBehavior ioBehavior) in /_/src/MySqlConnector/Core/ResultSet.cs:line 37\r\n   at MySqlConnector.MySqlDataReader.ActivateResultSet(CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 133\r\n   at MySqlConnector.MySqlDataReader.InitAsync(CommandListPosition commandListPosition, ICommandPayloadCreator payloadCreator, IDictionary`2 cachedProcedures, IMySqlCommand command, CommandBehavior behavior, Activity activity, IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 489\r\n   at MySqlConnector.Core.CommandExecutor.ExecuteReaderAsync(C', NULL, NULL, '2026-11-13 08:13:10.349'),
(66, 'ERROR', '[nghia@127.0.0.1:54557] Handler 0x0012 loi: MySqlConnector.MySqlException (0x80004005): Field \'ReactionType\' doesn\'t have a default value\r\n   at MySqlConnector.Core.ServerSession.ReceiveReplyAsync(IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/Core/ServerSession.cs:line 1185\r\n   at MySqlConnector.Core.ResultSet.ReadResultSetHeaderAsync(IOBehavior ioBehavior) in /_/src/MySqlConnector/Core/ResultSet.cs:line 37\r\n   at MySqlConnector.MySqlDataReader.ActivateResultSet(CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 133\r\n   at MySqlConnector.MySqlDataReader.InitAsync(CommandListPosition commandListPosition, ICommandPayloadCreator payloadCreator, IDictionary`2 cachedProcedures, IMySqlCommand command, CommandBehavior behavior, Activity activity, IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 489\r\n   at MySqlConnector.Core.CommandExecutor.ExecuteReaderAsync(C', NULL, NULL, '2026-11-13 08:13:14.066'),
(67, 'ERROR', '[nghia@127.0.0.1:54557] Handler 0x0012 loi: MySqlConnector.MySqlException (0x80004005): Field \'ReactionType\' doesn\'t have a default value\r\n   at MySqlConnector.Core.ServerSession.ReceiveReplyAsync(IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/Core/ServerSession.cs:line 1185\r\n   at MySqlConnector.Core.ResultSet.ReadResultSetHeaderAsync(IOBehavior ioBehavior) in /_/src/MySqlConnector/Core/ResultSet.cs:line 37\r\n   at MySqlConnector.MySqlDataReader.ActivateResultSet(CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 133\r\n   at MySqlConnector.MySqlDataReader.InitAsync(CommandListPosition commandListPosition, ICommandPayloadCreator payloadCreator, IDictionary`2 cachedProcedures, IMySqlCommand command, CommandBehavior behavior, Activity activity, IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 489\r\n   at MySqlConnector.Core.CommandExecutor.ExecuteReaderAsync(C', NULL, NULL, '2026-11-13 08:15:08.693'),
(68, 'SOCKET_EVENT', 'Server đã dừng.', NULL, NULL, '2026-11-13 08:18:48.585'),
(69, 'SOCKET_EVENT', 'Client ngắt kết nối: nghia@127.0.0.1:54557', NULL, NULL, '2026-11-13 08:18:48.587'),
(70, 'SOCKET_EVENT', 'Server lắng nghe tại 0.0.0.0:9000', NULL, NULL, '2026-11-13 08:18:53.370'),
(71, 'SOCKET_EVENT', 'Client kết nối: 127.0.0.1:58612', NULL, NULL, '2026-11-13 08:18:59.730'),
(72, 'INFO', 'nghia đăng nhập từ 127.0.0.1', NULL, NULL, '2026-11-13 08:18:59.771'),
(73, 'ERROR', '[nghia@127.0.0.1:58612] Handler 0x0012 loi: MySqlConnector.MySqlException (0x80004005): Field \'ReactionType\' doesn\'t have a default value\r\n   at MySqlConnector.Core.ServerSession.ReceiveReplyAsync(IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/Core/ServerSession.cs:line 1185\r\n   at MySqlConnector.Core.ResultSet.ReadResultSetHeaderAsync(IOBehavior ioBehavior) in /_/src/MySqlConnector/Core/ResultSet.cs:line 37\r\n   at MySqlConnector.MySqlDataReader.ActivateResultSet(CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 133\r\n   at MySqlConnector.MySqlDataReader.InitAsync(CommandListPosition commandListPosition, ICommandPayloadCreator payloadCreator, IDictionary`2 cachedProcedures, IMySqlCommand command, CommandBehavior behavior, Activity activity, IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 489\r\n   at MySqlConnector.Core.CommandExecutor.ExecuteReaderAsync(C', NULL, NULL, '2026-11-13 08:19:04.040'),
(74, 'ERROR', '[nghia@127.0.0.1:58612] Handler 0x0012 loi: MySqlConnector.MySqlException (0x80004005): Field \'ReactionType\' doesn\'t have a default value\r\n   at MySqlConnector.Core.ServerSession.ReceiveReplyAsync(IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/Core/ServerSession.cs:line 1185\r\n   at MySqlConnector.Core.ResultSet.ReadResultSetHeaderAsync(IOBehavior ioBehavior) in /_/src/MySqlConnector/Core/ResultSet.cs:line 37\r\n   at MySqlConnector.MySqlDataReader.ActivateResultSet(CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 133\r\n   at MySqlConnector.MySqlDataReader.InitAsync(CommandListPosition commandListPosition, ICommandPayloadCreator payloadCreator, IDictionary`2 cachedProcedures, IMySqlCommand command, CommandBehavior behavior, Activity activity, IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 489\r\n   at MySqlConnector.Core.CommandExecutor.ExecuteReaderAsync(C', NULL, NULL, '2026-11-13 08:19:12.157'),
(75, 'SOCKET_EVENT', 'Server đã dừng.', NULL, NULL, '2026-11-13 08:19:22.563'),
(76, 'SOCKET_EVENT', 'Client ngắt kết nối: nghia@127.0.0.1:58612', NULL, NULL, '2026-11-13 08:19:22.563'),
(77, 'INFO', 'nghia đã offline.', NULL, NULL, '2026-11-13 08:19:22.603'),
(78, 'SOCKET_EVENT', 'Server lắng nghe tại 0.0.0.0:9000', NULL, NULL, '2026-11-13 08:19:53.056'),
(79, 'SOCKET_EVENT', 'Client kết nối: 127.0.0.1:56169', NULL, NULL, '2026-11-13 08:20:01.927'),
(80, 'INFO', 'nghia đăng nhập từ 127.0.0.1', NULL, NULL, '2026-11-13 08:20:01.974'),
(81, 'SOCKET_EVENT', 'Server đã dừng.', NULL, NULL, '2026-11-13 08:26:19.564'),
(82, 'SOCKET_EVENT', 'Client ngắt kết nối: nghia@127.0.0.1:56169', NULL, NULL, '2026-11-13 08:26:19.569'),
(83, 'SOCKET_EVENT', 'Server lắng nghe tại 0.0.0.0:9000', NULL, NULL, '2026-11-13 08:26:21.174'),
(84, 'SOCKET_EVENT', 'Client kết nối: 127.0.0.1:61685', NULL, NULL, '2026-11-13 08:26:30.522'),
(85, 'INFO', 'nghia đăng nhập từ 127.0.0.1', NULL, NULL, '2026-11-13 08:26:30.565'),
(86, 'SOCKET_EVENT', 'Server đã dừng.', NULL, NULL, '2026-11-13 08:26:45.914'),
(87, 'SOCKET_EVENT', 'Client ngắt kết nối: nghia@127.0.0.1:61685', NULL, NULL, '2026-11-13 08:26:45.916'),
(88, 'SOCKET_EVENT', 'Server lắng nghe tại 0.0.0.0:9000', NULL, NULL, '2026-11-13 08:26:58.393'),
(89, 'SOCKET_EVENT', 'Client kết nối: 127.0.0.1:60495', NULL, NULL, '2026-11-13 08:27:10.104'),
(90, 'INFO', 'nghia đăng nhập từ 127.0.0.1', NULL, NULL, '2026-11-13 08:27:10.152'),
(91, 'SOCKET_EVENT', 'Client ngắt kết nối: nghia@127.0.0.1:60495', NULL, NULL, '2026-11-13 08:27:31.854'),
(92, 'INFO', 'nghia đã offline.', NULL, NULL, '2026-11-13 08:27:31.893'),
(93, 'SOCKET_EVENT', 'Server đã dừng.', NULL, NULL, '2026-11-13 08:27:33.809'),
(94, 'SOCKET_EVENT', 'Server lắng nghe tại 0.0.0.0:9000', NULL, NULL, '2026-11-13 08:27:53.919'),
(95, 'SOCKET_EVENT', 'Server đã dừng.', NULL, NULL, '2026-11-13 08:28:09.235'),
(96, 'SOCKET_EVENT', 'Server lắng nghe tại 0.0.0.0:9000', NULL, NULL, '2026-11-13 08:28:16.648'),
(97, 'SOCKET_EVENT', 'Client kết nối: 127.0.0.1:56169', NULL, NULL, '2026-11-13 08:28:39.847'),
(98, 'INFO', 'nghia đăng nhập từ 127.0.0.1', NULL, NULL, '2026-11-13 08:28:39.904'),
(99, 'SOCKET_EVENT', 'Client ngắt kết nối: nghia@127.0.0.1:56169', NULL, NULL, '2026-11-13 08:32:29.217'),
(100, 'INFO', 'nghia đã offline.', NULL, NULL, '2026-11-13 08:32:29.229'),
(101, 'SOCKET_EVENT', 'Client kết nối: 127.0.0.1:62720', NULL, NULL, '2026-11-13 08:33:59.210'),
(102, 'INFO', 'nghia đăng nhập từ 127.0.0.1', NULL, NULL, '2026-11-13 08:33:59.230'),
(103, 'SOCKET_EVENT', 'Client ngắt kết nối: nghia@127.0.0.1:62720', NULL, NULL, '2026-11-13 08:34:08.491'),
(104, 'INFO', 'nghia đã offline.', NULL, NULL, '2026-11-13 08:34:08.504'),
(105, 'SOCKET_EVENT', 'Server đã dừng.', NULL, NULL, '2026-11-13 08:34:27.321'),
(106, 'SOCKET_EVENT', 'Server lắng nghe tại 0.0.0.0:9000', NULL, NULL, '2026-11-13 08:34:55.637'),
(107, 'SOCKET_EVENT', 'Client kết nối: 127.0.0.1:61960', NULL, NULL, '2026-11-13 08:35:01.909'),
(108, 'INFO', 'nghia đăng nhập từ 127.0.0.1', NULL, NULL, '2026-11-13 08:35:01.948'),
(109, 'SOCKET_EVENT', 'Server đã dừng.', NULL, NULL, '2026-11-13 08:40:41.332'),
(110, 'SOCKET_EVENT', 'Client ngắt kết nối: nghia@127.0.0.1:61960', NULL, NULL, '2026-11-13 08:40:41.333'),
(111, 'INFO', 'nghia đã offline.', NULL, NULL, '2026-11-13 08:40:41.348'),
(112, 'SOCKET_EVENT', 'Server lắng nghe tại 0.0.0.0:9000', NULL, NULL, '2026-11-13 08:40:58.799'),
(113, 'SOCKET_EVENT', 'Client kết nối: 127.0.0.1:49687', NULL, NULL, '2026-11-13 08:41:04.747'),
(114, 'INFO', 'nghia đăng nhập từ 127.0.0.1', NULL, NULL, '2026-11-13 08:41:04.766'),
(115, 'SOCKET_EVENT', 'Client ngắt kết nối: nghia@127.0.0.1:49687', NULL, NULL, '2026-11-13 08:41:17.399'),
(116, 'INFO', 'nghia đã offline.', NULL, NULL, '2026-11-13 08:41:17.402'),
(117, 'SOCKET_EVENT', 'Server đã dừng.', NULL, NULL, '2026-11-13 08:41:20.491'),
(118, 'SOCKET_EVENT', 'Server lắng nghe tại 0.0.0.0:9000', NULL, NULL, '2026-11-13 14:30:54.939'),
(119, 'SOCKET_EVENT', 'Client kết nối: 127.0.0.1:57343', NULL, NULL, '2026-11-13 14:31:48.277'),
(120, 'INFO', 'nghia đăng nhập từ 127.0.0.1', NULL, NULL, '2026-11-13 14:31:48.334'),
(121, 'INFO', 'nghia gửi lời mời kết bạn tới user #2.', NULL, NULL, '2026-11-13 14:32:21.556'),
(122, 'INFO', 'nghia gửi lời mời kết bạn tới user #5.', NULL, NULL, '2026-11-13 14:32:23.328'),
(123, 'INFO', 'nghia gửi lời mời kết bạn tới user #9.', NULL, NULL, '2026-11-13 14:32:24.233'),
(124, 'INFO', 'nghia gửi lời mời kết bạn tới user #11.', NULL, NULL, '2026-11-13 14:32:25.020'),
(125, 'INFO', 'nghia gửi lời mời kết bạn tới user #13.', NULL, NULL, '2026-11-13 14:32:26.032'),
(126, 'INFO', 'nghia gửi lời mời kết bạn tới user #16.', NULL, NULL, '2026-11-13 14:32:26.697'),
(127, 'INFO', 'nghia thu hồi tin nhắn #16.', NULL, NULL, '2026-11-13 14:34:52.509'),
(128, 'SOCKET_EVENT', 'Client ngắt kết nối: nghia@127.0.0.1:57343', NULL, NULL, '2026-11-13 16:37:54.443'),
(129, 'INFO', 'nghia đã offline.', NULL, NULL, '2026-11-13 16:37:54.447'),
(130, 'SOCKET_EVENT', 'Server lắng nghe tại 0.0.0.0:9000', NULL, NULL, '2026-11-14 14:02:56.500'),
(131, 'SOCKET_EVENT', 'Client kết nối: 127.0.0.1:63872', NULL, NULL, '2026-11-14 14:03:30.684'),
(132, 'INFO', 'nghia đăng nhập từ 127.0.0.1', NULL, NULL, '2026-11-14 14:03:30.728'),
(133, 'SOCKET_EVENT', 'Client kết nối: 127.0.0.1:51488', NULL, NULL, '2026-11-14 14:05:43.371'),
(134, 'INFO', 'bia đăng nhập từ 127.0.0.1', NULL, NULL, '2026-11-14 14:05:43.387'),
(135, 'SOCKET_EVENT', 'Server đã dừng.', NULL, NULL, '2026-11-14 14:07:10.768'),
(136, 'SOCKET_EVENT', 'Client ngắt kết nối: nghia@127.0.0.1:63872', NULL, NULL, '2026-11-14 14:07:10.770'),
(137, 'SOCKET_EVENT', 'Client ngắt kết nối: bia@127.0.0.1:51488', NULL, NULL, '2026-11-14 14:07:10.770'),
(138, 'INFO', 'bia đã offline.', NULL, NULL, '2026-11-14 14:07:10.774'),
(139, 'SOCKET_EVENT', 'Server lắng nghe tại 0.0.0.0:9000', NULL, NULL, '2026-11-14 14:11:34.793'),
(140, 'SOCKET_EVENT', 'Client kết nối: 127.0.0.1:64061', NULL, NULL, '2026-11-14 14:11:49.132'),
(141, 'INFO', 'nghia đăng nhập từ 127.0.0.1', NULL, NULL, '2026-11-14 14:11:49.173'),
(142, 'ERROR', '[nghia@127.0.0.1:64061] Handler 0x0012 loi: MySqlConnector.MySqlException (0x80004005): Field \'ReactionType\' doesn\'t have a default value\r\n   at MySqlConnector.Core.ServerSession.ReceiveReplyAsync(IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/Core/ServerSession.cs:line 1185\r\n   at MySqlConnector.Core.ResultSet.ReadResultSetHeaderAsync(IOBehavior ioBehavior) in /_/src/MySqlConnector/Core/ResultSet.cs:line 37\r\n   at MySqlConnector.MySqlDataReader.ActivateResultSet(CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 133\r\n   at MySqlConnector.MySqlDataReader.InitAsync(CommandListPosition commandListPosition, ICommandPayloadCreator payloadCreator, IDictionary`2 cachedProcedures, IMySqlCommand command, CommandBehavior behavior, Activity activity, IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 489\r\n   at MySqlConnector.Core.CommandExecutor.ExecuteReaderAsync(C', NULL, NULL, '2026-11-14 14:12:18.071'),
(143, 'SOCKET_EVENT', 'Client ngắt kết nối: nghia@127.0.0.1:64061', NULL, NULL, '2026-11-14 14:12:22.462'),
(144, 'INFO', 'nghia đã offline.', NULL, NULL, '2026-11-14 14:12:22.470'),
(145, 'SOCKET_EVENT', 'Client kết nối: 127.0.0.1:64619', NULL, NULL, '2026-11-14 14:12:38.886'),
(146, 'WARN', 'Đăng nhập thất bại \'nghia\' từ 127.0.0.1 (lần 1).', NULL, NULL, '2026-11-14 14:12:38.915'),
(147, 'INFO', 'nghia đăng nhập từ 127.0.0.1', NULL, NULL, '2026-11-14 14:12:42.255'),
(148, 'ERROR', '[nghia@127.0.0.1:64619] Handler 0x0012 loi: MySqlConnector.MySqlException (0x80004005): Field \'ReactionType\' doesn\'t have a default value\r\n   at MySqlConnector.Core.ServerSession.ReceiveReplyAsync(IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/Core/ServerSession.cs:line 1185\r\n   at MySqlConnector.Core.ResultSet.ReadResultSetHeaderAsync(IOBehavior ioBehavior) in /_/src/MySqlConnector/Core/ResultSet.cs:line 37\r\n   at MySqlConnector.MySqlDataReader.ActivateResultSet(CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 133\r\n   at MySqlConnector.MySqlDataReader.InitAsync(CommandListPosition commandListPosition, ICommandPayloadCreator payloadCreator, IDictionary`2 cachedProcedures, IMySqlCommand command, CommandBehavior behavior, Activity activity, IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 489\r\n   at MySqlConnector.Core.CommandExecutor.ExecuteReaderAsync(C', NULL, NULL, '2026-11-14 14:13:15.407'),
(149, 'ERROR', '[nghia@127.0.0.1:64619] Handler 0x0012 loi: MySqlConnector.MySqlException (0x80004005): Field \'ReactionType\' doesn\'t have a default value\r\n   at MySqlConnector.Core.ServerSession.ReceiveReplyAsync(IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/Core/ServerSession.cs:line 1185\r\n   at MySqlConnector.Core.ResultSet.ReadResultSetHeaderAsync(IOBehavior ioBehavior) in /_/src/MySqlConnector/Core/ResultSet.cs:line 37\r\n   at MySqlConnector.MySqlDataReader.ActivateResultSet(CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 133\r\n   at MySqlConnector.MySqlDataReader.InitAsync(CommandListPosition commandListPosition, ICommandPayloadCreator payloadCreator, IDictionary`2 cachedProcedures, IMySqlCommand command, CommandBehavior behavior, Activity activity, IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 489\r\n   at MySqlConnector.Core.CommandExecutor.ExecuteReaderAsync(C', NULL, NULL, '2026-11-14 14:13:22.678'),
(150, 'ERROR', '[nghia@127.0.0.1:64619] Handler 0x0012 loi: MySqlConnector.MySqlException (0x80004005): Field \'ReactionType\' doesn\'t have a default value\r\n   at MySqlConnector.Core.ServerSession.ReceiveReplyAsync(IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/Core/ServerSession.cs:line 1185\r\n   at MySqlConnector.Core.ResultSet.ReadResultSetHeaderAsync(IOBehavior ioBehavior) in /_/src/MySqlConnector/Core/ResultSet.cs:line 37\r\n   at MySqlConnector.MySqlDataReader.ActivateResultSet(CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 133\r\n   at MySqlConnector.MySqlDataReader.InitAsync(CommandListPosition commandListPosition, ICommandPayloadCreator payloadCreator, IDictionary`2 cachedProcedures, IMySqlCommand command, CommandBehavior behavior, Activity activity, IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 489\r\n   at MySqlConnector.Core.CommandExecutor.ExecuteReaderAsync(C', NULL, NULL, '2026-11-14 14:13:52.661'),
(151, 'ERROR', '[nghia@127.0.0.1:64619] Handler 0x0012 loi: MySqlConnector.MySqlException (0x80004005): Field \'ReactionType\' doesn\'t have a default value\r\n   at MySqlConnector.Core.ServerSession.ReceiveReplyAsync(IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/Core/ServerSession.cs:line 1185\r\n   at MySqlConnector.Core.ResultSet.ReadResultSetHeaderAsync(IOBehavior ioBehavior) in /_/src/MySqlConnector/Core/ResultSet.cs:line 37\r\n   at MySqlConnector.MySqlDataReader.ActivateResultSet(CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 133\r\n   at MySqlConnector.MySqlDataReader.InitAsync(CommandListPosition commandListPosition, ICommandPayloadCreator payloadCreator, IDictionary`2 cachedProcedures, IMySqlCommand command, CommandBehavior behavior, Activity activity, IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 489\r\n   at MySqlConnector.Core.CommandExecutor.ExecuteReaderAsync(C', NULL, NULL, '2026-11-14 14:13:56.813'),
(152, 'ERROR', '[nghia@127.0.0.1:64619] Handler 0x0012 loi: MySqlConnector.MySqlException (0x80004005): Field \'ReactionType\' doesn\'t have a default value\r\n   at MySqlConnector.Core.ServerSession.ReceiveReplyAsync(IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/Core/ServerSession.cs:line 1185\r\n   at MySqlConnector.Core.ResultSet.ReadResultSetHeaderAsync(IOBehavior ioBehavior) in /_/src/MySqlConnector/Core/ResultSet.cs:line 37\r\n   at MySqlConnector.MySqlDataReader.ActivateResultSet(CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 133\r\n   at MySqlConnector.MySqlDataReader.InitAsync(CommandListPosition commandListPosition, ICommandPayloadCreator payloadCreator, IDictionary`2 cachedProcedures, IMySqlCommand command, CommandBehavior behavior, Activity activity, IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 489\r\n   at MySqlConnector.Core.CommandExecutor.ExecuteReaderAsync(C', NULL, NULL, '2026-11-14 14:17:09.929'),
(153, 'SOCKET_EVENT', 'Client kết nối: 127.0.0.1:63609', NULL, NULL, '2026-11-14 14:18:23.841'),
(154, 'INFO', 'bia đăng nhập từ 127.0.0.1', NULL, NULL, '2026-11-14 14:18:23.859'),
(155, 'ERROR', '[nghia@127.0.0.1:64619] Handler 0x0012 loi: MySqlConnector.MySqlException (0x80004005): Field \'ReactionType\' doesn\'t have a default value\r\n   at MySqlConnector.Core.ServerSession.ReceiveReplyAsync(IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/Core/ServerSession.cs:line 1185\r\n   at MySqlConnector.Core.ResultSet.ReadResultSetHeaderAsync(IOBehavior ioBehavior) in /_/src/MySqlConnector/Core/ResultSet.cs:line 37\r\n   at MySqlConnector.MySqlDataReader.ActivateResultSet(CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 133\r\n   at MySqlConnector.MySqlDataReader.InitAsync(CommandListPosition commandListPosition, ICommandPayloadCreator payloadCreator, IDictionary`2 cachedProcedures, IMySqlCommand command, CommandBehavior behavior, Activity activity, IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 489\r\n   at MySqlConnector.Core.CommandExecutor.ExecuteReaderAsync(C', NULL, NULL, '2026-11-14 14:19:25.346'),
(156, 'SOCKET_EVENT', 'Client ngắt kết nối: bia@127.0.0.1:63609', NULL, NULL, '2026-11-14 14:31:03.351'),
(157, 'SOCKET_EVENT', 'Client ngắt kết nối: nghia@127.0.0.1:64619', NULL, NULL, '2026-11-14 14:31:03.351'),
(158, 'SOCKET_EVENT', 'Server đã dừng.', NULL, NULL, '2026-11-14 14:31:03.351'),
(159, 'INFO', 'bia đã offline.', NULL, NULL, '2026-11-14 14:31:03.355'),
(160, 'INFO', 'nghia đã offline.', NULL, NULL, '2026-11-14 14:31:03.366'),
(161, 'SOCKET_EVENT', 'Server lắng nghe tại 0.0.0.0:9000', NULL, NULL, '2026-11-14 14:32:39.958'),
(162, 'SOCKET_EVENT', 'Client kết nối: 127.0.0.1:60031', NULL, NULL, '2026-11-14 14:32:59.152'),
(163, 'INFO', 'nghia đăng nhập từ 127.0.0.1', NULL, NULL, '2026-11-14 14:32:59.197'),
(164, 'WARN', 'Dich vu dich tra ve HTTP 429.', NULL, NULL, '2026-11-14 14:33:02.689'),
(165, 'WARN', 'Dich vu dich tra ve HTTP 429.', NULL, NULL, '2026-11-14 14:33:05.363'),
(166, 'WARN', 'Dich vu dich tra ve HTTP 429.', NULL, NULL, '2026-11-14 14:33:06.872'),
(167, 'WARN', 'Dich vu dich tra ve HTTP 429.', NULL, NULL, '2026-11-14 14:33:09.071'),
(168, 'WARN', 'Dich vu dich tra ve HTTP 429.', NULL, NULL, '2026-11-14 14:33:11.904'),
(169, 'WARN', 'Dich vu dich tra ve HTTP 429.', NULL, NULL, '2026-11-14 14:33:16.829'),
(170, 'WARN', 'Dich vu dich tra ve HTTP 429.', NULL, NULL, '2026-11-14 14:33:22.978'),
(171, 'WARN', 'Dich vu dich tra ve HTTP 429.', NULL, NULL, '2026-11-14 14:33:26.029'),
(172, 'ERROR', '[nghia@127.0.0.1:60031] Handler 0x0012 loi: MySqlConnector.MySqlException (0x80004005): Field \'ReactionType\' doesn\'t have a default value\r\n   at MySqlConnector.Core.ServerSession.ReceiveReplyAsync(IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/Core/ServerSession.cs:line 1185\r\n   at MySqlConnector.Core.ResultSet.ReadResultSetHeaderAsync(IOBehavior ioBehavior) in /_/src/MySqlConnector/Core/ResultSet.cs:line 37\r\n   at MySqlConnector.MySqlDataReader.ActivateResultSet(CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 133\r\n   at MySqlConnector.MySqlDataReader.InitAsync(CommandListPosition commandListPosition, ICommandPayloadCreator payloadCreator, IDictionary`2 cachedProcedures, IMySqlCommand command, CommandBehavior behavior, Activity activity, IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 489\r\n   at MySqlConnector.Core.CommandExecutor.ExecuteReaderAsync(C', NULL, NULL, '2026-11-14 14:33:30.405'),
(173, 'WARN', 'Dich vu dich tra ve HTTP 429.', NULL, NULL, '2026-11-14 14:33:44.369'),
(174, 'SOCKET_EVENT', 'Server đã dừng.', NULL, NULL, '2026-11-14 14:41:33.385'),
(175, 'SOCKET_EVENT', 'Client ngắt kết nối: nghia@127.0.0.1:60031', NULL, NULL, '2026-11-14 14:41:33.387'),
(176, 'INFO', 'nghia đã offline.', NULL, NULL, '2026-11-14 14:41:33.400'),
(177, 'SOCKET_EVENT', 'Server lắng nghe tại 0.0.0.0:9000', NULL, NULL, '2026-11-14 14:41:59.982'),
(178, 'SOCKET_EVENT', 'Client kết nối: 127.0.0.1:65403', NULL, NULL, '2026-11-14 14:42:23.079'),
(179, 'INFO', 'nghia đăng nhập từ 127.0.0.1', NULL, NULL, '2026-11-14 14:42:23.112'),
(180, 'WARN', 'Dich vu dich tra ve HTTP 429.', NULL, NULL, '2026-11-14 14:42:26.641'),
(181, 'WARN', 'Dich vu dich tra ve HTTP 429.', NULL, NULL, '2026-11-14 14:42:28.682'),
(182, 'SOCKET_EVENT', 'Client kết nối: 127.0.0.1:53438', NULL, NULL, '2026-11-14 14:42:55.281'),
(183, 'INFO', 'bia đăng nhập từ 127.0.0.1', NULL, NULL, '2026-11-14 14:42:55.298'),
(184, 'WARN', 'Dich vu dich tra ve HTTP 429.', NULL, NULL, '2026-11-14 14:43:25.127'),
(185, 'WARN', 'Dich vu dich tra ve HTTP 429.', NULL, NULL, '2026-11-14 14:43:26.295'),
(186, 'WARN', 'Dich vu dich tra ve HTTP 429.', NULL, NULL, '2026-11-14 14:43:26.974'),
(187, 'WARN', 'Dich vu dich tra ve HTTP 429.', NULL, NULL, '2026-11-14 14:43:27.697'),
(188, 'WARN', 'Dich vu dich tra ve HTTP 429.', NULL, NULL, '2026-11-14 14:43:28.887'),
(189, 'WARN', 'Dich vu dich tra ve HTTP 429.', NULL, NULL, '2026-11-14 14:43:30.888'),
(190, 'WARN', 'Dich vu dich tra ve HTTP 429.', NULL, NULL, '2026-11-14 14:43:34.177'),
(191, 'WARN', 'Dich vu dich tra ve HTTP 429.', NULL, NULL, '2026-11-14 14:43:35.141'),
(192, 'SOCKET_EVENT', 'Client ngắt kết nối: nghia@127.0.0.1:65403', NULL, NULL, '2026-11-14 14:45:14.303'),
(193, 'INFO', 'nghia đã offline.', NULL, NULL, '2026-11-14 14:45:14.317'),
(194, 'SOCKET_EVENT', 'Client ngắt kết nối: bia@127.0.0.1:53438', NULL, NULL, '2026-11-14 14:45:15.901'),
(195, 'INFO', 'bia đã offline.', NULL, NULL, '2026-11-14 14:45:15.914'),
(196, 'SOCKET_EVENT', 'Server đã dừng.', NULL, NULL, '2026-11-14 14:45:19.631'),
(197, 'SOCKET_EVENT', 'Server lắng nghe tại 0.0.0.0:9000', NULL, NULL, '2026-11-14 14:45:20.818'),
(198, 'SOCKET_EVENT', 'Client kết nối: 127.0.0.1:56501', NULL, NULL, '2026-11-14 14:45:42.897'),
(199, 'INFO', 'nghia đăng nhập từ 127.0.0.1', NULL, NULL, '2026-11-14 14:45:42.913'),
(200, 'SOCKET_EVENT', 'Client kết nối: 127.0.0.1:56508', NULL, NULL, '2026-11-14 14:45:58.536'),
(201, 'INFO', 'bia đăng nhập từ 127.0.0.1', NULL, NULL, '2026-11-14 14:45:58.569'),
(202, 'WARN', 'Dich that bai: A task was canceled.', NULL, NULL, '2026-11-14 14:50:06.019'),
(203, 'SOCKET_EVENT', 'Server đã dừng.', NULL, NULL, '2026-11-14 15:02:26.116'),
(204, 'SOCKET_EVENT', 'Client ngắt kết nối: nghia@127.0.0.1:56501', NULL, NULL, '2026-11-14 15:02:26.116'),
(205, 'SOCKET_EVENT', 'Client ngắt kết nối: bia@127.0.0.1:56508', NULL, NULL, '2026-11-14 15:02:26.117'),
(206, 'INFO', 'bia đã offline.', NULL, NULL, '2026-11-14 15:02:26.131'),
(207, 'INFO', 'nghia đã offline.', NULL, NULL, '2026-11-14 15:02:26.131'),
(208, 'SOCKET_EVENT', 'Server lắng nghe tại 0.0.0.0:9000', NULL, NULL, '2026-11-14 15:03:07.098'),
(209, 'SOCKET_EVENT', 'Client kết nối: 127.0.0.1:56386', NULL, NULL, '2026-11-14 15:03:23.434'),
(210, 'INFO', 'nghia đăng nhập từ 127.0.0.1', NULL, NULL, '2026-11-14 15:03:23.462'),
(211, 'SOCKET_EVENT', 'Client ngắt kết nối: nghia@127.0.0.1:56386', NULL, NULL, '2026-11-14 15:03:53.343'),
(212, 'INFO', 'nghia đã offline.', NULL, NULL, '2026-11-14 15:03:53.356'),
(213, 'SOCKET_EVENT', 'Server đã dừng.', NULL, NULL, '2026-11-14 15:04:12.834'),
(214, 'SOCKET_EVENT', 'Server lắng nghe tại 0.0.0.0:9000', NULL, NULL, '2026-11-14 15:04:58.387'),
(215, 'SOCKET_EVENT', 'Client kết nối: 127.0.0.1:59414', NULL, NULL, '2026-11-14 15:05:16.551'),
(216, 'INFO', 'nghia đăng nhập từ 127.0.0.1', NULL, NULL, '2026-11-14 15:05:16.579'),
(217, 'INFO', 'nghia gửi tệp \"rvtool247.py\" (628,866 byte).', NULL, NULL, '2026-11-14 15:05:26.283');
INSERT INTO `systemlogs` (`Id`, `Level`, `Message`, `UserId`, `ClientIp`, `CreatedAt`) VALUES
(218, 'INFO', 'nghia gửi ảnh \"Screenshot 2026-11-14 213852.png\" (63,148 byte).', NULL, NULL, '2026-11-14 15:05:48.091'),
(219, 'ERROR', '[nghia@127.0.0.1:59414] Handler 0x0012 loi: MySqlConnector.MySqlException (0x80004005): Field \'ReactionType\' doesn\'t have a default value\r\n   at MySqlConnector.Core.ServerSession.ReceiveReplyAsync(IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/Core/ServerSession.cs:line 1185\r\n   at MySqlConnector.Core.ResultSet.ReadResultSetHeaderAsync(IOBehavior ioBehavior) in /_/src/MySqlConnector/Core/ResultSet.cs:line 37\r\n   at MySqlConnector.MySqlDataReader.ActivateResultSet(CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 133\r\n   at MySqlConnector.MySqlDataReader.InitAsync(CommandListPosition commandListPosition, ICommandPayloadCreator payloadCreator, IDictionary`2 cachedProcedures, IMySqlCommand command, CommandBehavior behavior, Activity activity, IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 489\r\n   at MySqlConnector.Core.CommandExecutor.ExecuteReaderAsync(C', NULL, NULL, '2026-11-14 15:06:15.013'),
(220, 'SOCKET_EVENT', 'Client kết nối: 127.0.0.1:64850', NULL, NULL, '2026-11-14 15:06:49.158'),
(221, 'INFO', 'bia đăng nhập từ 127.0.0.1', NULL, NULL, '2026-11-14 15:06:49.174'),
(222, 'WARN', 'Dich vu dich tra ve HTTP 429.', NULL, NULL, '2026-11-14 15:07:29.588'),
(223, 'WARN', 'Dich vu dich tra ve HTTP 429.', NULL, NULL, '2026-11-14 15:07:31.996'),
(224, 'WARN', 'Dich vu dich tra ve HTTP 429.', NULL, NULL, '2026-11-14 15:07:33.363'),
(225, 'WARN', 'Dich vu dich tra ve HTTP 429.', NULL, NULL, '2026-11-14 15:07:34.338'),
(226, 'WARN', 'Dich vu dich tra ve HTTP 429.', NULL, NULL, '2026-11-14 15:07:35.213'),
(227, 'WARN', 'Dich vu dich tra ve HTTP 429.', NULL, NULL, '2026-11-14 15:07:36.065'),
(228, 'WARN', 'Dich vu dich tra ve HTTP 429.', NULL, NULL, '2026-11-14 15:07:37.280'),
(229, 'WARN', 'Dich vu dich tra ve HTTP 429.', NULL, NULL, '2026-11-14 15:07:44.403'),
(230, 'WARN', 'Dich vu dich tra ve HTTP 429.', NULL, NULL, '2026-11-14 15:07:46.431'),
(231, 'WARN', 'Dich vu dich tra ve HTTP 429.', NULL, NULL, '2026-11-14 15:08:06.188'),
(232, 'WARN', 'Dich vu dich tra ve HTTP 429.', NULL, NULL, '2026-11-14 15:08:08.399'),
(233, 'SOCKET_EVENT', 'Client ngắt kết nối: nghia@127.0.0.1:59414', NULL, NULL, '2026-11-14 15:08:11.758'),
(234, 'INFO', 'nghia đã offline.', NULL, NULL, '2026-11-14 15:08:11.770'),
(235, 'SOCKET_EVENT', 'Client ngắt kết nối: bia@127.0.0.1:64850', NULL, NULL, '2026-11-14 15:08:12.655'),
(236, 'INFO', 'bia đã offline.', NULL, NULL, '2026-11-14 15:08:12.658'),
(237, 'SOCKET_EVENT', 'Server đã dừng.', NULL, NULL, '2026-11-14 15:08:16.128'),
(238, 'SOCKET_EVENT', 'Server lắng nghe tại 0.0.0.0:9000', NULL, NULL, '2026-11-14 15:09:01.899'),
(239, 'SOCKET_EVENT', 'Client kết nối: 127.0.0.1:52225', NULL, NULL, '2026-11-14 15:09:15.615'),
(240, 'INFO', 'nghia đăng nhập từ 127.0.0.1', NULL, NULL, '2026-11-14 15:09:15.645'),
(241, 'SOCKET_EVENT', 'Client kết nối: 127.0.0.1:51765', NULL, NULL, '2026-11-14 15:09:35.213'),
(242, 'INFO', 'bia đăng nhập từ 127.0.0.1', NULL, NULL, '2026-11-14 15:09:35.230'),
(243, 'WARN', 'Dich vu dich tra ve HTTP 429.', NULL, NULL, '2026-11-14 15:09:45.826'),
(244, 'WARN', 'Dich vu dich tra ve HTTP 429.', NULL, NULL, '2026-11-14 15:09:47.862'),
(245, 'WARN', 'Dich vu dich tra ve HTTP 429.', NULL, NULL, '2026-11-14 15:09:48.839'),
(246, 'WARN', 'Dich vu dich tra ve HTTP 429.', NULL, NULL, '2026-11-14 15:09:49.443'),
(247, 'WARN', 'Dich vu dich tra ve HTTP 429.', NULL, NULL, '2026-11-14 15:09:49.946'),
(248, 'WARN', 'Dich vu dich tra ve HTTP 429.', NULL, NULL, '2026-11-14 15:09:50.351'),
(249, 'WARN', 'Dich vu dich tra ve HTTP 429.', NULL, NULL, '2026-11-14 15:09:58.463'),
(250, 'WARN', 'Dich vu dich tra ve HTTP 429.', NULL, NULL, '2026-11-14 15:09:59.907'),
(251, 'WARN', 'Dich vu dich tra ve HTTP 429.', NULL, NULL, '2026-11-14 15:10:07.360'),
(252, 'WARN', 'Dich vu dich tra ve HTTP 429.', NULL, NULL, '2026-11-14 15:10:12.739'),
(253, 'INFO', 'nghia gửi ảnh \"Screenshot 2026-11-14 211400.png\" (9,330 byte).', NULL, NULL, '2026-11-14 15:12:25.386'),
(254, 'INFO', 'nghia gửi tệp \"ChatSystem.zip\" (161,032 byte).', NULL, NULL, '2026-11-14 15:12:35.157'),
(255, 'ERROR', '[bia@127.0.0.1:51765] Handler 0x0012 loi: MySqlConnector.MySqlException (0x80004005): Field \'ReactionType\' doesn\'t have a default value\r\n   at MySqlConnector.Core.ServerSession.ReceiveReplyAsync(IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/Core/ServerSession.cs:line 1185\r\n   at MySqlConnector.Core.ResultSet.ReadResultSetHeaderAsync(IOBehavior ioBehavior) in /_/src/MySqlConnector/Core/ResultSet.cs:line 37\r\n   at MySqlConnector.MySqlDataReader.ActivateResultSet(CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 133\r\n   at MySqlConnector.MySqlDataReader.InitAsync(CommandListPosition commandListPosition, ICommandPayloadCreator payloadCreator, IDictionary`2 cachedProcedures, IMySqlCommand command, CommandBehavior behavior, Activity activity, IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 489\r\n   at MySqlConnector.Core.CommandExecutor.ExecuteReaderAsync(Com', NULL, NULL, '2026-11-14 15:15:01.737'),
(256, 'INFO', 'nghia gửi lời mời kết bạn tới user #18.', NULL, NULL, '2026-11-14 15:18:22.795'),
(257, 'INFO', 'nghia gửi tệp \"rvtool247.py\" (628,866 byte).', NULL, NULL, '2026-11-14 15:20:19.980'),
(258, 'SOCKET_EVENT', 'Client ngắt kết nối: bia@127.0.0.1:51765', NULL, NULL, '2026-11-14 15:20:34.906'),
(259, 'INFO', 'bia đã offline.', NULL, NULL, '2026-11-14 15:20:34.919'),
(260, 'SOCKET_EVENT', 'Client ngắt kết nối: nghia@127.0.0.1:52225', NULL, NULL, '2026-11-14 15:20:35.888'),
(261, 'INFO', 'nghia đã offline.', NULL, NULL, '2026-11-14 15:20:35.900'),
(262, 'SOCKET_EVENT', 'Server đã dừng.', NULL, NULL, '2026-11-14 15:20:38.751'),
(263, 'SOCKET_EVENT', 'Server lắng nghe tại 0.0.0.0:9000', NULL, NULL, '2026-11-16 04:26:06.903'),
(264, 'SOCKET_EVENT', 'Client kết nối: 127.0.0.1:62069', NULL, NULL, '2026-11-16 04:28:19.240'),
(265, 'INFO', 'nghia đăng nhập từ 127.0.0.1', NULL, NULL, '2026-11-16 04:28:19.279'),
(266, 'INFO', 'nghia tạo nhóm \"Nhóm chat đầu tiên\" (4 thành viên).', NULL, NULL, '2026-11-16 04:29:16.667'),
(267, 'SOCKET_EVENT', 'Client kết nối: 127.0.0.1:52711', NULL, NULL, '2026-11-16 04:29:59.412'),
(268, 'INFO', 'bia đăng nhập từ 127.0.0.1', NULL, NULL, '2026-11-16 04:29:59.453'),
(269, 'INFO', 'Admin gửi thông báo toàn hệ thống tới 2 người dùng.', NULL, NULL, '2026-11-16 04:31:04.822'),
(270, 'WARN', 'Admin đã đặt lại mật khẩu của admin về mặc định.', NULL, NULL, '2026-11-16 04:31:26.781'),
(271, 'ERROR', '[bia@127.0.0.1:52711] Handler 0x0012 loi: MySqlConnector.MySqlException (0x80004005): Field \'ReactionType\' doesn\'t have a default value\r\n   at MySqlConnector.Core.ServerSession.ReceiveReplyAsync(IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/Core/ServerSession.cs:line 1185\r\n   at MySqlConnector.Core.ResultSet.ReadResultSetHeaderAsync(IOBehavior ioBehavior) in /_/src/MySqlConnector/Core/ResultSet.cs:line 37\r\n   at MySqlConnector.MySqlDataReader.ActivateResultSet(CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 133\r\n   at MySqlConnector.MySqlDataReader.InitAsync(CommandListPosition commandListPosition, ICommandPayloadCreator payloadCreator, IDictionary`2 cachedProcedures, IMySqlCommand command, CommandBehavior behavior, Activity activity, IOBehavior ioBehavior, CancellationToken cancellationToken) in /_/src/MySqlConnector/MySqlDataReader.cs:line 489\r\n   at MySqlConnector.Core.CommandExecutor.ExecuteReaderAsync(Com', NULL, NULL, '2026-11-16 04:31:54.809'),
(272, 'SOCKET_EVENT', 'Client kết nối: 127.0.0.1:52663', NULL, NULL, '2026-11-16 04:32:30.382'),
(273, 'INFO', 'admin đăng nhập từ 127.0.0.1', NULL, NULL, '2026-11-16 04:32:30.401'),
(274, 'INFO', 'admin gửi lời mời kết bạn tới user #4.', NULL, NULL, '2026-11-16 04:32:52.708'),
(275, 'INFO', 'admin gửi lời mời kết bạn tới user #8.', NULL, NULL, '2026-11-16 04:32:53.718'),
(276, 'INFO', 'admin gửi lời mời kết bạn tới user #15.', NULL, NULL, '2026-11-16 04:33:02.929'),
(277, 'INFO', 'admin gửi lời mời kết bạn tới user #20.', NULL, NULL, '2026-11-16 04:33:03.794'),
(278, 'INFO', 'bia chấp nhận lời mời của user #1.', NULL, NULL, '2026-11-16 04:33:17.001'),
(279, 'INFO', 'nghia chấp nhận lời mời của user #1.', NULL, NULL, '2026-11-16 04:36:26.140'),
(280, 'SOCKET_EVENT', 'Server đã dừng.', NULL, NULL, '2026-11-16 07:42:20.935'),
(281, 'SOCKET_EVENT', 'Client ngắt kết nối: admin@127.0.0.1:52663', NULL, NULL, '2026-11-16 07:42:20.936'),
(282, 'SOCKET_EVENT', 'Client ngắt kết nối: nghia@127.0.0.1:62069', NULL, NULL, '2026-11-16 07:42:20.936'),
(283, 'SOCKET_EVENT', 'Client ngắt kết nối: bia@127.0.0.1:52711', NULL, NULL, '2026-11-16 07:42:20.936'),
(284, 'SOCKET_EVENT', 'Server lắng nghe tại 0.0.0.0:9000', NULL, NULL, '2026-11-16 09:17:49.573'),
(285, 'SOCKET_EVENT', 'Client kết nối: 127.0.0.1:61154', NULL, NULL, '2026-11-16 09:18:37.291'),
(286, 'INFO', 'nghia đăng nhập từ 127.0.0.1', NULL, NULL, '2026-11-16 09:18:37.320'),
(287, 'INFO', 'Admin gửi thông báo toàn hệ thống tới 1 người dùng.', NULL, NULL, '2026-11-16 13:19:17.353'),
(288, 'INFO', 'nghia gửi tệp \"MTool-Max_2.6.9_Crack_sign.apk\" (13,516,767 byte).', NULL, NULL, '2026-11-16 13:19:52.324'),
(289, 'SOCKET_EVENT', 'Server đã dừng.', NULL, NULL, '2026-11-16 13:30:39.546'),
(290, 'SOCKET_EVENT', 'Client ngắt kết nối: nghia@127.0.0.1:61154', NULL, NULL, '2026-11-16 13:30:39.547'),
(291, 'SOCKET_EVENT', 'Server lắng nghe tại 0.0.0.0:9000', NULL, NULL, '2026-11-17 01:31:32.136'),
(292, 'SOCKET_EVENT', 'Client kết nối: 127.0.0.1:53852', NULL, NULL, '2026-11-17 01:32:16.617'),
(293, 'INFO', 'nghia đăng nhập từ 127.0.0.1', NULL, NULL, '2026-11-17 01:32:16.669'),
(294, 'INFO', 'nghia gửi tệp \"ChatSystem.zip\" vào nhóm #1.', NULL, NULL, '2026-11-17 01:32:38.679'),
(295, 'SOCKET_EVENT', 'Client kết nối: 127.0.0.1:53266', NULL, NULL, '2026-11-17 01:33:07.852'),
(296, 'INFO', 'bia đăng nhập từ 127.0.0.1', NULL, NULL, '2026-11-17 01:33:07.913'),
(297, 'WARN', 'Dich vu dich tra ve HTTP 429.', NULL, NULL, '2026-11-17 01:35:05.252'),
(298, 'WARN', 'Dich vu dich tra ve HTTP 429.', NULL, NULL, '2026-11-17 01:35:08.555'),
(299, 'WARN', 'Dich vu dich tra ve HTTP 429.', NULL, NULL, '2026-11-17 01:35:11.009'),
(300, 'WARN', 'Dich vu dich tra ve HTTP 429.', NULL, NULL, '2026-11-17 01:35:13.473'),
(301, 'WARN', 'Dich vu dich tra ve HTTP 429.', NULL, NULL, '2026-11-17 01:35:37.982'),
(302, 'WARN', 'Dich vu dich tra ve HTTP 429.', NULL, NULL, '2026-11-17 01:36:21.054'),
(303, 'SOCKET_EVENT', 'Client ngắt kết nối: nghia@127.0.0.1:53852', NULL, NULL, '2026-11-17 01:36:27.447'),
(304, 'INFO', 'nghia đã offline.', NULL, NULL, '2026-11-17 01:36:27.452'),
(305, 'SOCKET_EVENT', 'Client ngắt kết nối: bia@127.0.0.1:53266', NULL, NULL, '2026-11-17 01:36:30.667'),
(306, 'INFO', 'bia đã offline.', NULL, NULL, '2026-11-17 01:36:30.707'),
(307, 'SOCKET_EVENT', 'Client kết nối: 127.0.0.1:63015', NULL, NULL, '2026-11-17 01:36:48.179'),
(308, 'INFO', 'nghia đăng nhập từ 127.0.0.1', NULL, NULL, '2026-11-17 01:36:48.206'),
(309, 'WARN', 'Dich vu dich tra ve HTTP 429.', NULL, NULL, '2026-11-17 01:36:51.001'),
(310, 'WARN', 'Dich vu dich tra ve HTTP 429.', NULL, NULL, '2026-11-17 01:36:54.177'),
(311, 'WARN', 'Dich vu dich tra ve HTTP 429.', NULL, NULL, '2026-11-17 01:36:54.997'),
(312, 'WARN', 'Dich vu dich tra ve HTTP 429.', NULL, NULL, '2026-11-17 01:36:56.010'),
(313, 'WARN', 'Dich vu dich tra ve HTTP 429.', NULL, NULL, '2026-11-17 01:37:06.116'),
(314, 'INFO', 'nghia bật phê duyệt thành viên mới của nhóm #1.', NULL, NULL, '2026-11-17 01:37:32.465');

-- --------------------------------------------------------

--
-- Cấu trúc bảng cho bảng `users`
--

CREATE TABLE `users` (
  `Id` int NOT NULL,
  `Username` varchar(50) COLLATE utf8mb4_unicode_ci NOT NULL,
  `PasswordHash` char(64) COLLATE utf8mb4_unicode_ci NOT NULL,
  `DisplayName` varchar(100) COLLATE utf8mb4_unicode_ci NOT NULL,
  `AvatarPath` varchar(260) COLLATE utf8mb4_unicode_ci DEFAULT NULL,
  `Role` tinyint NOT NULL DEFAULT '0',
  `IsOnline` tinyint NOT NULL DEFAULT '0',
  `IsBanned` tinyint NOT NULL DEFAULT '0',
  `CreatedAt` datetime NOT NULL DEFAULT (utc_timestamp()),
  `LastSeenAt` datetime DEFAULT NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

--
-- Đang đổ dữ liệu cho bảng `users`
--

INSERT INTO `users` (`Id`, `Username`, `PasswordHash`, `DisplayName`, `AvatarPath`, `Role`, `IsOnline`, `IsBanned`, `CreatedAt`, `LastSeenAt`) VALUES
(1, 'admin', '8d969eef6ecad3c29a3a629280e686cf0c3f5d5a86aff3ca12020c923adc6c92', 'Administrator', NULL, 1, 0, 0, '2026-10-28 14:30:52', '2026-11-16 07:42:20'),
(2, 'test7821', 'ec5676a0731d7774933de93cfab9634886e921bea06954177b7077aaa33c7660', 'Nguoi Test', NULL, 0, 0, 0, '2026-11-05 15:03:10', '2026-11-05 15:03:10'),
(4, 'nghia', '8d969eef6ecad3c29a3a629280e686cf0c3f5d5a86aff3ca12020c923adc6c92', 'nghia', NULL, 0, 1, 0, '2026-11-05 15:04:23', '2026-11-17 01:36:27'),
(5, 'test9644', 'ec5676a0731d7774933de93cfab9634886e921bea06954177b7077aaa33c7660', 'Nguoi Test', NULL, 0, 0, 0, '2026-11-06 08:10:38', '2026-11-06 08:10:38'),
(8, 'nghia1', '8d969eef6ecad3c29a3a629280e686cf0c3f5d5a86aff3ca12020c923adc6c92', 'nghia', NULL, 0, 0, 0, '2026-11-06 08:11:39', '2026-11-10 07:24:23'),
(9, 'test1235', 'ec5676a0731d7774933de93cfab9634886e921bea06954177b7077aaa33c7660', 'Nguoi Test', NULL, 0, 0, 0, '2026-11-06 08:18:21', '2026-11-06 08:18:21'),
(11, 'test8015', 'ec5676a0731d7774933de93cfab9634886e921bea06954177b7077aaa33c7660', 'Nguoi Test', NULL, 0, 0, 0, '2026-11-07 02:26:08', '2026-11-07 02:26:08'),
(13, 'test8585', 'ec5676a0731d7774933de93cfab9634886e921bea06954177b7077aaa33c7660', 'Nguoi Test', NULL, 0, 0, 0, '2026-11-09 01:11:33', '2026-11-09 01:11:33'),
(15, 'bia', '8d969eef6ecad3c29a3a629280e686cf0c3f5d5a86aff3ca12020c923adc6c92', 'bia', NULL, 0, 0, 0, '2026-11-09 01:29:15', '2026-11-17 01:36:30'),
(16, 'test9754', 'ec5676a0731d7774933de93cfab9634886e921bea06954177b7077aaa33c7660', 'Nguoi Test', NULL, 0, 0, 0, '2026-11-10 06:04:39', '2026-11-10 06:04:39'),
(18, 'test9398', 'ec5676a0731d7774933de93cfab9634886e921bea06954177b7077aaa33c7660', 'Nguoi Test', NULL, 0, 0, 0, '2026-11-10 07:20:52', '2026-11-10 07:20:52'),
(20, 'bia1', '8d969eef6ecad3c29a3a629280e686cf0c3f5d5a86aff3ca12020c923adc6c92', 'bia1', NULL, 0, 0, 0, '2026-11-10 07:43:15', NULL);

--
-- Chỉ mục cho các bảng đã đổ
--

--
-- Chỉ mục cho bảng `blacklistwords`
--
ALTER TABLE `blacklistwords`
  ADD PRIMARY KEY (`Id`),
  ADD UNIQUE KEY `Word` (`Word`),
  ADD KEY `FK_BW_Admin` (`AddedBy`);

--
-- Chỉ mục cho bảng `chatfiles`
--
ALTER TABLE `chatfiles`
  ADD PRIMARY KEY (`Id`),
  ADD KEY `IX_ChatFiles_Message` (`MessageId`),
  ADD KEY `IX_ChatFiles_Sender` (`SenderId`);

--
-- Chỉ mục cho bảng `friends`
--
ALTER TABLE `friends`
  ADD PRIMARY KEY (`UserId`,`FriendId`),
  ADD KEY `FK_Friends_Friend` (`FriendId`);

--
-- Chỉ mục cho bảng `groupjoinrequests`
--
ALTER TABLE `groupjoinrequests`
  ADD PRIMARY KEY (`Id`),
  ADD KEY `IX_GroupJoinRequests_Group` (`GroupId`,`Status`);

--
-- Chỉ mục cho bảng `groupmembers`
--
ALTER TABLE `groupmembers`
  ADD PRIMARY KEY (`GroupId`,`UserId`),
  ADD KEY `FK_GM_User` (`UserId`);

--
-- Chỉ mục cho bảng `groups`
--
ALTER TABLE `groups`
  ADD PRIMARY KEY (`Id`),
  ADD KEY `FK_Groups_Owner` (`OwnerId`);

--
-- Chỉ mục cho bảng `messagedeletions`
--
ALTER TABLE `messagedeletions`
  ADD PRIMARY KEY (`MessageId`,`UserId`),
  ADD KEY `FK_MD_User` (`UserId`);

--
-- Chỉ mục cho bảng `messagereactions`
--
ALTER TABLE `messagereactions`
  ADD PRIMARY KEY (`MessageId`,`UserId`),
  ADD KEY `FK_MR_User` (`UserId`);

--
-- Chỉ mục cho bảng `messages`
--
ALTER TABLE `messages`
  ADD PRIMARY KEY (`Id`),
  ADD KEY `FK_Msg_Receiver` (`ReceiverId`),
  ADD KEY `IX_Msg_Direct` (`SenderId`,`ReceiverId`,`SentAt`),
  ADD KEY `IX_Msg_Group` (`GroupId`,`SentAt`);

--
-- Chỉ mục cho bảng `messagetranslations`
--
ALTER TABLE `messagetranslations`
  ADD PRIMARY KEY (`MessageId`,`TargetLang`);

--
-- Chỉ mục cho bảng `systemlogs`
--
ALTER TABLE `systemlogs`
  ADD PRIMARY KEY (`Id`),
  ADD KEY `IX_Logs_Time` (`CreatedAt`);

--
-- Chỉ mục cho bảng `users`
--
ALTER TABLE `users`
  ADD PRIMARY KEY (`Id`),
  ADD UNIQUE KEY `Username` (`Username`),
  ADD KEY `IX_Users_DisplayName` (`DisplayName`);

--
-- AUTO_INCREMENT cho các bảng đã đổ
--

--
-- AUTO_INCREMENT cho bảng `blacklistwords`
--
ALTER TABLE `blacklistwords`
  MODIFY `Id` int NOT NULL AUTO_INCREMENT, AUTO_INCREMENT=2;

--
-- AUTO_INCREMENT cho bảng `chatfiles`
--
ALTER TABLE `chatfiles`
  MODIFY `Id` bigint NOT NULL AUTO_INCREMENT, AUTO_INCREMENT=8;

--
-- AUTO_INCREMENT cho bảng `groupjoinrequests`
--
ALTER TABLE `groupjoinrequests`
  MODIFY `Id` int NOT NULL AUTO_INCREMENT;

--
-- AUTO_INCREMENT cho bảng `groups`
--
ALTER TABLE `groups`
  MODIFY `Id` int NOT NULL AUTO_INCREMENT, AUTO_INCREMENT=2;

--
-- AUTO_INCREMENT cho bảng `messages`
--
ALTER TABLE `messages`
  MODIFY `Id` bigint NOT NULL AUTO_INCREMENT;

--
-- AUTO_INCREMENT cho bảng `systemlogs`
--
ALTER TABLE `systemlogs`
  MODIFY `Id` bigint NOT NULL AUTO_INCREMENT;

--
-- AUTO_INCREMENT cho bảng `users`
--
ALTER TABLE `users`
  MODIFY `Id` int NOT NULL AUTO_INCREMENT, AUTO_INCREMENT=21;

--
-- Các ràng buộc cho các bảng đã đổ
--

--
-- Các ràng buộc cho bảng `blacklistwords`
--
ALTER TABLE `blacklistwords`
  ADD CONSTRAINT `FK_BW_Admin` FOREIGN KEY (`AddedBy`) REFERENCES `users` (`Id`);

--
-- Các ràng buộc cho bảng `friends`
--
ALTER TABLE `friends`
  ADD CONSTRAINT `FK_Friends_Friend` FOREIGN KEY (`FriendId`) REFERENCES `users` (`Id`),
  ADD CONSTRAINT `FK_Friends_User` FOREIGN KEY (`UserId`) REFERENCES `users` (`Id`);

--
-- Các ràng buộc cho bảng `groupmembers`
--
ALTER TABLE `groupmembers`
  ADD CONSTRAINT `FK_GM_Group` FOREIGN KEY (`GroupId`) REFERENCES `groups` (`Id`) ON DELETE CASCADE,
  ADD CONSTRAINT `FK_GM_User` FOREIGN KEY (`UserId`) REFERENCES `users` (`Id`);

--
-- Các ràng buộc cho bảng `groups`
--
ALTER TABLE `groups`
  ADD CONSTRAINT `FK_Groups_Owner` FOREIGN KEY (`OwnerId`) REFERENCES `users` (`Id`);

--
-- Các ràng buộc cho bảng `messagedeletions`
--
ALTER TABLE `messagedeletions`
  ADD CONSTRAINT `FK_MD_Msg` FOREIGN KEY (`MessageId`) REFERENCES `messages` (`Id`) ON DELETE CASCADE,
  ADD CONSTRAINT `FK_MD_User` FOREIGN KEY (`UserId`) REFERENCES `users` (`Id`);

--
-- Các ràng buộc cho bảng `messagereactions`
--
ALTER TABLE `messagereactions`
  ADD CONSTRAINT `FK_MR_Msg` FOREIGN KEY (`MessageId`) REFERENCES `messages` (`Id`) ON DELETE CASCADE,
  ADD CONSTRAINT `FK_MR_User` FOREIGN KEY (`UserId`) REFERENCES `users` (`Id`);

--
-- Các ràng buộc cho bảng `messages`
--
ALTER TABLE `messages`
  ADD CONSTRAINT `FK_Msg_Group` FOREIGN KEY (`GroupId`) REFERENCES `groups` (`Id`),
  ADD CONSTRAINT `FK_Msg_Receiver` FOREIGN KEY (`ReceiverId`) REFERENCES `users` (`Id`),
  ADD CONSTRAINT `FK_Msg_Sender` FOREIGN KEY (`SenderId`) REFERENCES `users` (`Id`);

--
-- Các ràng buộc cho bảng `messagetranslations`
--
ALTER TABLE `messagetranslations`
  ADD CONSTRAINT `FK_MT_Msg` FOREIGN KEY (`MessageId`) REFERENCES `messages` (`Id`) ON DELETE CASCADE;
COMMIT;

/*!40101 SET CHARACTER_SET_CLIENT=@OLD_CHARACTER_SET_CLIENT */;
/*!40101 SET CHARACTER_SET_RESULTS=@OLD_CHARACTER_SET_RESULTS */;
/*!40101 SET COLLATION_CONNECTION=@OLD_COLLATION_CONNECTION */;
