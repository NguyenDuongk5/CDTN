using CDTN.BLL.Auth;

namespace CDTN.Tests;

public class PasswordPolicyTests
{
    [Theory]
    [InlineData("abc12345")]
    [InlineData("MatKhau2026")]
    [InlineData("Mậtkhẩu99")]
    public void Valid_passwords_pass(string password) =>
        Assert.Empty(PasswordPolicy.Validate(password, "sv001"));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc123")]        // ngắn hơn 8
    [InlineData("abcdefghij")]    // không có số
    [InlineData("1234567890")]    // không có chữ
    [InlineData("abcd 12345")]    // có khoảng trắng
    public void Invalid_passwords_fail(string? password) =>
        Assert.NotEmpty(PasswordPolicy.Validate(password));

    [Fact]
    public void Password_equal_to_username_fails() =>
        Assert.NotEmpty(PasswordPolicy.Validate("SV2026abc", "sv2026ABC"));

    [Fact]
    public void Password_over_72_bytes_fails() =>
        Assert.NotEmpty(PasswordPolicy.Validate(new string('a', 70) + "123"));
}

public class PasswordGeneratorTests
{
    [Fact]
    public void Generated_passwords_satisfy_policy_and_are_unique()
    {
        var set = new HashSet<string>();
        for (var i = 0; i < 200; i++)
        {
            var pwd = PasswordGenerator.Generate();
            Assert.Equal(PasswordGenerator.DefaultLength, pwd.Length);
            Assert.Empty(PasswordPolicy.Validate(pwd));
            Assert.DoesNotContain(pwd, c => "0Oo1lI".Contains(c));
            set.Add(pwd);
        }
        Assert.Equal(200, set.Count);
    }

    [Fact]
    public void Too_short_length_is_rejected() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => PasswordGenerator.Generate(PasswordPolicy.MinLength - 1));
}

public class PasswordHasherTests
{
    [Fact]
    public void Hash_verifies_and_is_not_plaintext()
    {
        var hash = TestHelpers.Hasher.Hash("abc12345");
        Assert.NotEqual("abc12345", hash);
        Assert.StartsWith("$2", hash);
        Assert.True(TestHelpers.Hasher.Verify("abc12345", hash));
        Assert.False(TestHelpers.Hasher.Verify("abc12346", hash));
    }

    [Fact]
    public void Malformed_hash_returns_false_instead_of_throwing() =>
        Assert.False(TestHelpers.Hasher.Verify("abc12345", "not-a-bcrypt-hash"));
}
