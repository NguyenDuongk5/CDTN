using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace CDTN.DAL.Conventions;

/// <summary>Chuyển enum C# (PascalCase) sang chuỗi UPPER_SNAKE_CASE khi lưu xuống DB và ngược lại.</summary>
public class UpperSnakeEnumConverter<TEnum> : ValueConverter<TEnum, string> where TEnum : struct, Enum
{
    public UpperSnakeEnumConverter()
        : base(v => ToUpperSnake(v.ToString()), v => Parse(v))
    {
    }

    public static string ToUpperSnake(string name) =>
        Regex.Replace(name, "(?<=[a-z0-9])([A-Z])", "_$1").ToUpperInvariant();

    private static TEnum Parse(string value) =>
        Enum.Parse<TEnum>(value.Replace("_", string.Empty), ignoreCase: true);
}
