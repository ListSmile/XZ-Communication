namespace XZCommunication;

/// <summary>
/// 通用 Tag 实现。Value 以 object? 形式承载, 适配任何 TagDataType。
/// 强类型访问由调用方按需 cast。
/// </summary>
public sealed class BoundTag : Tag
{
    /// <summary>
    /// 创建绑定到指定连接与地址的通用 Tag。
    /// </summary>
    /// <param name="connectionName">所属连接名。</param>
    /// <param name="address">点位地址对象。</param>
    /// <param name="name">可选显示名。</param>
    public BoundTag(string connectionName, ITagAddress address, string? name = null)
        : base(connectionName, address, name)
    {
    }
}
