namespace XZCommunication;

/// <summary>
/// 连接配置 POCO 基类。各协议派生出自己的具体配置类型。
/// 此类纯数据, 不引用任何 UI 程序集; 可加 [Category]/[DisplayName] 等 BCL 元数据,
/// UI 层 (PropertyGrid / DataTemplate) 自行读取展示。
/// </summary>
public abstract class ConnectionConfigBase
{
    /// <summary>与 IConnectionDriver.Scheme 对应, 用于反序列化时定位驱动。</summary>
    public abstract string Scheme { get; }

    /// <summary>读写默认超时 (毫秒)。0 或负值表示由驱动决定。</summary>
    public int TimeoutMilliseconds { get; set; } = 3000;
}
