namespace MSM.COMMON.Dtos;

public record WebhookAckDto(
    bool Accepted,
    string EventType,
    string? Message
);
