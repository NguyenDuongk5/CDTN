namespace CDTN.BLL.Auth;

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string password, string hash);
    bool NeedsRehash(string hash);
}

/// <summary>BCrypt với work factor 12 (mặc định). Test dùng work factor thấp để chạy nhanh.</summary>
public sealed class BCryptPasswordHasher(int workFactor = BCryptPasswordHasher.DefaultWorkFactor) : IPasswordHasher
{
    public const int DefaultWorkFactor = 12;

    public string Hash(string password) => BCrypt.Net.BCrypt.HashPassword(password, workFactor);

    public bool Verify(string password, string hash)
    {
        try
        {
            return BCrypt.Net.BCrypt.Verify(password, hash);
        }
        catch (BCrypt.Net.SaltParseException)
        {
            return false;
        }
    }

    public bool NeedsRehash(string hash) => BCrypt.Net.BCrypt.PasswordNeedsRehash(hash, workFactor);
}
