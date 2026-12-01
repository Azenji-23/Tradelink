namespace TradeLink.Models;

public class Message
{
    public int Id { get; set; }

    public int ConversationId { get; set; }
    public Conversation? Conversation { get; set; }

    public int SenderId { get; set; }
    public User? Sender { get; set; }

    public string Body { get; set; } = "";
    public DateTime SentAt { get; set; } = DateTime.UtcNow;
    public DateTime? ReadAt { get; set; }          // null = unread, used for the inbox count (FR-027)

    public List<MessageAttachment> Attachments { get; set; } = new();
}
