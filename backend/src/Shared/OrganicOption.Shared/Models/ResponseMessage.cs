namespace OrganicOption.Shared.Models;

/// <summary>Error/info envelope written by the exception middleware (same shape as the reference service).</summary>
public class ResponseMessage<T>
{
    private string? _errorMessage;

    public ResponseMessage() { }
    public ResponseMessage(T result) => Result = result;

    public T? Result { get; set; }
    public string? Message { get; set; }
    public MessageType MessageType { get; set; } = MessageType.Information;
    public bool IsError { get; private set; }
    public int StatusCode { get; set; }
    public int ErrorCode { get; set; }

    public string? ErrorMessage
    {
        get => _errorMessage;
        set
        {
            _errorMessage = value;
            IsError = !string.IsNullOrWhiteSpace(value);
        }
    }

    public string? TraceId { get; set; }
}

public enum MessageType
{
    Information = 1,
    Warning = 2,
    Error = 3
}
