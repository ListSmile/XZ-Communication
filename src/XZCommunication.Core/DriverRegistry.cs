using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace XZCommunication;

/// <summary>线程安全的协议驱动注册表。重复注册同名 Scheme 抛 InvalidOperationException。</summary>
public sealed class DriverRegistry : IDriverRegistry
{
    private readonly object _gate = new();
    private readonly Dictionary<string, IConnectionDriver> _drivers =
        new(StringComparer.OrdinalIgnoreCase);

    public void Register(IConnectionDriver driver)
    {
        if (driver is null) throw new ArgumentNullException(nameof(driver));
        if (string.IsNullOrWhiteSpace(driver.Scheme))
            throw new ArgumentException("Driver.Scheme 不能为空。", nameof(driver));

        lock (_gate)
        {
            if (_drivers.ContainsKey(driver.Scheme))
                throw new InvalidOperationException($"已存在 Scheme 为 '{driver.Scheme}' 的驱动。");
            _drivers[driver.Scheme] = driver;
        }
    }

    public IConnectionDriver Resolve(string scheme)
    {
        if (TryResolve(scheme, out var driver) && driver is not null) return driver;
        throw new KeyNotFoundException($"未找到 Scheme 为 '{scheme}' 的驱动。请先调用 Register。");
    }

    public bool TryResolve(string scheme, out IConnectionDriver? driver)
    {
        if (string.IsNullOrWhiteSpace(scheme))
        {
            driver = null;
            return false;
        }
        lock (_gate) return _drivers.TryGetValue(scheme, out driver);
    }

    public IReadOnlyCollection<IConnectionDriver> All
    {
        get { lock (_gate) return new ReadOnlyCollection<IConnectionDriver>(_drivers.Values.ToList()); }
    }
}
