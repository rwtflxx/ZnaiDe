namespace LostFound.Data;

public sealed class ChatConversation
{
    public int ApplicationId { get; set; }
    public string ListingTitle { get; set; } = string.Empty;
    public string ApplicationStatus { get; set; } = string.Empty;
    public string ListingStatus { get; set; } = string.Empty;
    public string OtherUserName { get; set; } = string.Empty;
    public string InitialText { get; set; } = string.Empty;
    public bool CanSend => ChatRules.CanSendInStatus(ApplicationStatus, ListingStatus);
    public List<ChatMessage> Messages { get; } = new();
}

public sealed class ChatMessage
{
    public int MessageId { get; set; }
    public int SenderId { get; set; }
    public string SenderName { get; set; } = string.Empty;
    public string? Body { get; set; }
    public DateTime SentAt { get; set; }
    public List<ChatAttachment> Attachments { get; } = new();
}

public sealed class ChatAttachment
{
    public int AttachmentId { get; set; }
    public string OriginalFileName { get; set; } = string.Empty;
    public string StorageKey { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
}

public sealed class NewChatAttachment
{
    public required string StorageKey { get; init; }
    public required string OriginalFileName { get; init; }
    public required string ContentType { get; init; }
    public long FileSizeBytes { get; init; }
}
