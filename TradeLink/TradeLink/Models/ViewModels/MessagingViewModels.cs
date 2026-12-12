namespace TradeLink.Models;

public class ConversationItemVm
{
    public int ConversationId { get; set; }
    public int CounterpartUserId { get; set; }
    public string CounterpartName { get; set; } = "";
    public string? CounterpartPhoto { get; set; }
    public string CounterpartRole { get; set; } = "";
    public string LastMessagePreview { get; set; } = "";
    public DateTime? LastMessageAt { get; set; }
    public int UnreadCount { get; set; }
    public string? JobTitle { get; set; }
}

public class MessageItemVm
{
    public int Id { get; set; }
    public int SenderId { get; set; }
    public bool IsMine { get; set; }
    public string Body { get; set; } = "";
    public DateTime SentAt { get; set; }
    public List<string> AttachmentPaths { get; set; } = new();
}

public class RequestInfoVm
{
    public int JobRequestId { get; set; }
    public string Title { get; set; } = "";
    public string TradeName { get; set; } = "";
    public string CityName { get; set; } = "";
    public DateOnly PreferredDate { get; set; }
    public string Status { get; set; } = "";
    public string BudgetText { get; set; } = "";
    public string Description { get; set; } = "";
    public string DetailUrl { get; set; } = "";
}

public class MessagesIndexVm
{
    public string? SearchQuery { get; set; }
    public int? ActiveConversationId { get; set; }
    public List<ConversationItemVm> Contacts { get; set; } = new();
    public ConversationItemVm? ActiveContact { get; set; }
    public string? ActiveContactPhone { get; set; }
    public List<MessageItemVm> Messages { get; set; } = new();
    public RequestInfoVm? RequestInfo { get; set; }
}
