namespace TradeLink.Models;

// optional table (FR-026, Should)
// cheaper option: one nullable PhotoPath column on Message
public class MessageAttachment
{
    public int Id { get; set; }

    public int MessageId { get; set; }
    public Message? Message { get; set; }

    public string FilePath { get; set; } = "";
}
