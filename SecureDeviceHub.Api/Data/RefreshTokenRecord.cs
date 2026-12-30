namespace SecureDeviceHub.Api.Data;

// Historical hashes make refresh-token reuse detectable, without persisting plaintext.
public sealed class RefreshTokenRecord
{
    public string TokenHash { get; set; } = string.Empty;
    public Guid SessionId { get; set; }
    public RefreshSession Session { get; set; } = null!;
}
