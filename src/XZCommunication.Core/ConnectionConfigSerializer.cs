using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace XZCommunication;

/// <summary>
/// 多态 ConnectionConfigBase 的 JSON 转换器。读 "scheme" 字段, 通过 IDriverRegistry
/// 取到具体 ConfigType, 然后用 System.Text.Json 反序列化为该类型。
/// 写入时以运行时实际类型序列化, 确保派生字段都写出。
/// </summary>
internal sealed class ConnectionConfigJsonConverter : JsonConverter<ConnectionConfigBase>
{
    private readonly IDriverRegistry _drivers;

    /// <summary>
    /// 初始化多态配置转换器。
    /// </summary>
    /// <param name="drivers">用于按 scheme 解析具体配置类型的驱动注册表。</param>
    public ConnectionConfigJsonConverter(IDriverRegistry drivers) => _drivers = drivers;

    /// <summary>
    /// 反序列化入口: 先读取 JSON 中的 scheme, 再按驱动声明的 ConfigType 进行二次反序列化。
    /// </summary>
    public override ConnectionConfigBase Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using var doc = JsonDocument.ParseValue(ref reader);
        var root = doc.RootElement;

        // 兼容 camelCase / PascalCase
        if (!TryGetCaseInsensitive(root, "scheme", out var schemeEl) || schemeEl.ValueKind != JsonValueKind.String)
            throw new JsonException("配置缺少 'scheme' 字段, 无法定位驱动。");
        var scheme = schemeEl.GetString();
        if (string.IsNullOrEmpty(scheme))
            throw new JsonException("'scheme' 字段不能为空。");

        if (!_drivers.TryResolve(scheme!, out var driver) || driver is null)
            throw new JsonException($"未找到 scheme='{scheme}' 的驱动, 请先注册。");

        var json = root.GetRawText();
        var result = (ConnectionConfigBase?)JsonSerializer.Deserialize(json, driver.ConfigType, options);
        if (result is null) throw new JsonException($"反序列化为 {driver.ConfigType.Name} 失败。");
        return result;
    }

    /// <summary>
    /// 序列化入口: 按运行时实际类型输出, 避免丢失派生配置字段。
    /// </summary>
    public override void Write(Utf8JsonWriter writer, ConnectionConfigBase value, JsonSerializerOptions options)
    {
        // 用运行时类型序列化; 由于 ConnectionConfigBase 是抽象的, 不会触发对自身的递归。
        JsonSerializer.Serialize(writer, value, value.GetType(), options);
    }

    /// <summary>
    /// 在 JsonElement 对象中进行不区分大小写的属性查找。
    /// </summary>
    private static bool TryGetCaseInsensitive(JsonElement obj, string name, out JsonElement value)
    {
        foreach (var prop in obj.EnumerateObject())
        {
            if (string.Equals(prop.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                value = prop.Value;
                return true;
            }
        }
        value = default;
        return false;
    }
}

/// <summary>
/// 基于 System.Text.Json 的连接配置文件读写助手。
/// 使用前确保 <see cref="IDriverRegistry"/> 已注册所有出现过的 scheme。
/// </summary>
public sealed class ConnectionConfigSerializer
{
    private readonly JsonSerializerOptions _options;

    /// <summary>
    /// 初始化配置序列化器。
    /// </summary>
    /// <param name="drivers">必须已注册全部会出现在配置中的 scheme。</param>
    public ConnectionConfigSerializer(IDriverRegistry drivers)
    {
        if (drivers is null) throw new ArgumentNullException(nameof(drivers));
        _options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
            WriteIndented = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        };
        _options.Converters.Add(new ConnectionConfigJsonConverter(drivers));
    }

    /// <summary>将配置文件对象序列化为 JSON 字符串。</summary>
    public string Serialize(ConnectionConfigFile file) =>
        JsonSerializer.Serialize(file, _options);

    /// <summary>
    /// 从 JSON 字符串反序列化配置对象。反序列化失败时抛出 <see cref="JsonException"/>。
    /// </summary>
    public ConnectionConfigFile Deserialize(string json)
    {
        var result = JsonSerializer.Deserialize<ConnectionConfigFile>(json, _options);
        return result ?? new ConnectionConfigFile();
    }

    /// <summary>将配置对象写入磁盘文件。</summary>
    /// <param name="path">目标文件路径。</param>
    /// <param name="file">待保存配置。</param>
    public void SaveToFile(string path, ConnectionConfigFile file)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("path 不能为空。", nameof(path));
        File.WriteAllText(path, Serialize(file));
    }

    /// <summary>从磁盘读取并反序列化配置文件。</summary>
    /// <param name="path">配置文件路径。</param>
    public ConnectionConfigFile LoadFromFile(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("path 不能为空。", nameof(path));
        if (!File.Exists(path)) throw new FileNotFoundException("配置文件不存在。", path);
        return Deserialize(File.ReadAllText(path));
    }
}
