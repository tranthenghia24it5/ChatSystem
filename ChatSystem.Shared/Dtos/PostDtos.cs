using System;
using System.Collections.Generic;

namespace ChatSystem.Shared.Dtos;

public static class PostLimits
{
    public const int MaxContent = 2000;
    public const int PageSize = 10;
    public const int MaxImageUploadBytes = 3 * 1024 * 1024;    // anh bai viet Client gui toi da 3 MB (da thu nho ~100-400 KB)
    public const int MaxImageSide = 960;
}

/// <summary>Ai xem duoc bai viet: cong khai (ca nguoi la vao trang ca nhan) hoac chi ban be.</summary>
public static class PostVisibility
{
    public const int Public = 0;
    public const int Friends = 1;
}

public sealed class PostReactionCount
{
    public int Type { get; set; }      // ReactionTypes 1..6
    public int Count { get; set; }
}

public sealed class PostDto
{
    public long PostId { get; set; }
    public int UserId { get; set; }                    // tac gia
    public string AuthorName { get; set; } = "";
    public string Content { get; set; } = "";
    public bool HasImage { get; set; }
    public int ImageWidth { get; set; }
    public int ImageHeight { get; set; }
    public int Visibility { get; set; }                // PostVisibility
    public DateTime CreatedAt { get; set; }            // UTC
    public List<PostReactionCount> Reactions { get; set; } = new();
    public int MyReaction { get; set; }                // cam xuc cua nguoi xem (0 = chua tha)
}

public sealed class PostCreateRequest
{
    public string Content { get; set; } = "";
    public int Visibility { get; set; }
    public byte[]? ImageData { get; set; }             // JPEG da thu nho (tuy chon); Server giai ma lai va chuan hoa
}

public sealed class PostListRequest
{
    public int UserId { get; set; }                    // chu trang ca nhan; <= 0 = chinh minh
    public long? BeforePostId { get; set; }            // phan trang: chi lay bai cu hon
    public int Limit { get; set; } = PostLimits.PageSize;
}

public sealed class PostListResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = "";
    public List<PostDto> Posts { get; set; } = new();
    public bool HasMore { get; set; }
}

/// <summary>Phan hoi chung cho Post_Create / Post_React (Post la trang thai moi nhat cua bai) va Post_Delete.</summary>
public sealed class PostResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = "";
    public PostDto? Post { get; set; }
}

public sealed class PostIdRequest
{
    public long PostId { get; set; }
}

public sealed class PostReactRequest
{
    public long PostId { get; set; }
    public int Type { get; set; }                      // 1..6 tha / doi, 0 go
}

public sealed class PostImageResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = "";
    public byte[]? Data { get; set; }
}
