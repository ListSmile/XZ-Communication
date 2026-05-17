using System.Collections.Generic;
using Autofac;
using Microsoft.Extensions.Logging;

namespace XZCommunication.Extensions.Autofac;

/// <summary>
/// Autofac 注册模块。一次注册即可拿到 IConnectionManager / IDriverRegistry / ConnectionConfigSerializer。
///
/// 使用方式:
/// <code>
/// var builder = new ContainerBuilder();
/// builder.RegisterModule&lt;XZCommunicationModule&gt;();
/// builder.RegisterType&lt;ModbusTcpDriver&gt;().As&lt;IConnectionDriver&gt;().SingleInstance();
/// builder.RegisterType&lt;EthernetIpDriver&gt;().As&lt;IConnectionDriver&gt;().SingleInstance();
/// var container = builder.Build();
/// var manager = container.Resolve&lt;IConnectionManager&gt;();
/// </code>
///
/// 所有 As&lt;IConnectionDriver&gt;() 注册的驱动会在 IConnectionManager 第一次被 Resolve 时
/// 批量注入 IDriverRegistry。
/// </summary>
public sealed class XZCommunicationModule : Module
{
    protected override void Load(ContainerBuilder builder)
    {
        builder.RegisterType<DriverRegistry>()
               .As<IDriverRegistry>()
               .SingleInstance();

        builder.Register(c =>
        {
            var registry = c.Resolve<IDriverRegistry>();
            // 所有已注册为 IConnectionDriver 的驱动批量注入到注册表
            var drivers = c.Resolve<IEnumerable<IConnectionDriver>>();
            foreach (var driver in drivers)
            {
                if (!registry.TryResolve(driver.Scheme, out _))
                    registry.Register(driver);
            }

            var loggerFactory = c.ResolveOptional<ILoggerFactory>();
            return new ConnectionManager(registry, loggerFactory);
        })
        .As<IConnectionManager>()
        .SingleInstance();

        builder.Register(c => new ConnectionConfigSerializer(c.Resolve<IDriverRegistry>()))
               .AsSelf()
               .SingleInstance();
    }
}
