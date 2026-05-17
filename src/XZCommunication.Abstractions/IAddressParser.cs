namespace XZCommunication;

/// <summary>
/// 协议地址解析策略。每个协议提供自己的实现。
/// </summary>
public interface IAddressParser
{
    /// <summary>所属协议方案名, 与 IConnectionDriver.Scheme 对应。</summary>
    string Scheme { get; }

    /// <summary>
    /// 解析原生地址字符串。失败时返回 false 并通过 <paramref name="error"/> 给出说明,
    /// 不抛异常 (调用方可决定是否包装为 TagException)。
    /// </summary>
    bool TryParse(string raw, out ITagAddress? address, out string? error);

    /// <summary>将地址对象格式化回字符串。用于配置回写、日志展示。</summary>
    string Format(ITagAddress address);
}
