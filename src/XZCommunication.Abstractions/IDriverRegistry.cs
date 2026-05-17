using System.Collections.Generic;

namespace XZCommunication;

/// <summary>协议驱动注册表。允许运行时按 Scheme 解析驱动 (策略模式的注册中心)。</summary>
public interface IDriverRegistry
{
    /// <summary>注册一个驱动。重复注册同名 Scheme 抛 InvalidOperationException。</summary>
    void Register(IConnectionDriver driver);

    /// <summary>按 Scheme 解析驱动。未找到时抛 KeyNotFoundException。</summary>
    IConnectionDriver Resolve(string scheme);

    /// <summary>尝试解析驱动, 未找到返回 false。</summary>
    bool TryResolve(string scheme, out IConnectionDriver? driver);

    /// <summary>当前已注册的全部驱动。</summary>
    IReadOnlyCollection<IConnectionDriver> All { get; }
}
