# XZCommunication

一个面向工业现场的 **C# 通讯模块库**, 把 PLC/设备通讯封装成"连接 + 标签"两个核心抽象,
让 UI 和业务代码可以用 **数据绑定** 的方式直接读写远端 PLC 点位, 而不用关心底层协议细节。

- **协议**: Modbus TCP / Modbus RTU / 罗克韦尔 EtherNet/IP (ControlLogix / CompactLogix)
- **UI 控件**: 同时提供 WinForms 和 WPF 的可拖拽数据绑定控件; 也支持完全自定义 UI
- **运行时**: 后台批量扫描 + 自动重连 + 跨线程通知 (UI 无需手动 Invoke)
- **可扩展**: 协议层是显式 *策略模式*, 增加新协议只需实现 3 个接口
- **依赖**: 核心库零 UI 依赖 (只引用 `netstandard2.0`), UI 控件按需引用

---

## 项目结构

```
XZCommunication/
├─ src/
│  ├─ XZCommunication.Abstractions/        # 协议无关抽象 (IConnection / Tag / ITagAddress / 枚举)
│  ├─ XZCommunication.Core/                # 运行时 (ConnectionManager / BatchScheduler / 配置序列化)
│  ├─ XZCommunication.Extensions.Autofac/  # Autofac DI 集成模块
│  ├─ XZCommunication.Modbus/              # Modbus TCP + RTU 实现 (NModbus)
│  ├─ XZCommunication.EthernetIP/          # EtherNet/IP CIP 实现 (libplctag)
│  ├─ XZCommunication.WinForms/            # WinForms 数据绑定控件
│  └─ XZCommunication.Wpf/                 # WPF 数据绑定控件
├─ samples/
│  ├─ Sample.Console/                      # 最小化控制台演示
│  ├─ Sample.WinForms/                     # WinForms 绑定演示
│  ├─ Sample.Wpf/                          # WPF 绑定演示
│  └─ Sample.CustomUi/                     # 不引用 UI 控件库, 客户自带 UI 演示
└─ tests/
   ├─ XZCommunication.Core.Tests/
   ├─ XZCommunication.Modbus.Tests/
   └─ XZCommunication.EthernetIP.Tests/
```

---

## 架构总览

```
                         ┌──────────────────────────────────────────────┐
   UI 控件 / 业务代码     │   Tag (INotifyPropertyChanged)               │
                         │   绑定 .Value / .Quality / .Timestamp        │
                         └────────────────┬─────────────────────────────┘
                                          │
                         ┌────────────────▼─────────────────────────────┐
   Core (运行时)         │   ConnectionManager / BatchScheduler         │
                         │   - 批量扫描合并 + 节流                       │
                         │   - 重连策略 (指数退避)                       │
                         │   - JSON 多态配置                             │
                         └────────────────┬─────────────────────────────┘
                                          │  IConnection / IAddressParser / IConnectionDriver
                         ┌────────────────▼─────────────────────────────┐
   协议层 (策略实现)      │   Modbus / EthernetIP / 自定义协议           │
                         └──────────────────────────────────────────────┘
```

**策略模式**: 每个协议只需提供:
1. `IConnectionDriver` — 描述协议 (scheme + 配置类型 + 工厂方法)
2. `IAddressParser` — 把字符串地址解析成强类型 `ITagAddress`
3. `IConnection` — 实际的读写实现

`ConnectionManager` 通过 `IDriverRegistry` 持有所有已注册驱动, 按 `scheme` 字符串
分发, 与具体协议程序集没有任何编译期耦合。

---

## 快速开始

### 1. 控制台 (最小化用法)

```csharp
using Autofac;
using XZCommunication;
using XZCommunication.Extensions.Autofac;
using XZCommunication.Modbus;

var builder = new ContainerBuilder();
builder.RegisterModule<XZCommunicationModule>();
builder.RegisterType<ModbusTcpDriver>().As<IConnectionDriver>().SingleInstance();

await using var scope = builder.Build();
var manager = scope.Resolve<IConnectionManager>();

// 添加一条连接
manager.AddConnection("PLC1", new ModbusTcpConfig
{
    Host = "127.0.0.1",
    Port = 502,
    UnitId = 1,
    ByteOrder = ByteOrder.ABCD,
});

// 创建 Tag (路径格式: "{连接名}.{协议原生地址}")
var speed  = manager.CreateTag("PLC1.40001:int16",   "Speed");
var flow   = manager.CreateTag("PLC1.40003:float32", "Flow");
speed.ScanRate = TimeSpan.FromMilliseconds(500);

// 启动连接 (后台扫描自动开始)
foreach (var c in manager.Connections) _ = c.ConnectAsync();

// 订阅值变化
speed.ValueChanged += (s, e) =>
    Console.WriteLine($"Speed = {e.NewValue} @ {e.Timestamp:HH:mm:ss}");
```

### 2. WinForms 绑定

将控件 `TagTextBox` 拖到窗体, 在属性窗设置:

- `Manager` = 全局的 `IConnectionManager` 实例
- `TagPath` = `"PLC1.40001:int16"`

值会自动双向绑定, 按下 `Enter` 触发写入。`TagIndicator` (圆灯) /
`TagGrid` (批量列表) 用法相同。

### 3. WPF 绑定

```xml
<Window xmlns:xz="clr-namespace:XZCommunication.Wpf;assembly=XZCommunication.Wpf">
    <StackPanel>
        <xz:TagTextBox  Manager="{Binding Manager}" TagPath="PLC1.40001:int16"/>
        <xz:TagIndicator Manager="{Binding Manager}" TagPath="PLC1.00001:bool"/>
    </StackPanel>
</Window>
```

### 4. 完全自定义 UI

参考 `samples/Sample.CustomUi/Form1.cs`: 只引用 `Core` + `Modbus` + `Extensions.Autofac`,
直接订阅 `Tag.PropertyChanged` 或 `Tag.ValueChanged` 即可。Tag 在首次订阅时自动捕获
`SynchronizationContext`, 后台扫描得到的新值会自动 Post 到 UI 线程, 无需手动 `Invoke`。

---

## 地址语法

### Modbus

格式: `<Modicon>[:<类型>[(<长度>)]]`

| 起始位     | 区域                | 默认类型 | 可显式指定                                          |
| ---------- | ------------------- | -------- | --------------------------------------------------- |
| `0xxxx`    | Coil                | `bool`   | 只允许 `bool`                                       |
| `1xxxx`    | DiscreteInput       | `bool`   | 只允许 `bool`                                       |
| `3xxxx`    | InputRegister       | `int16`  | `int16/uint16/int32/uint32/float32/int64/float64/string[N]/<type>[N]` |
| `4xxxx`    | HoldingRegister     | `int16`  | 同上                                                |

支持 5 位 (`40001`) 和 6 位扩展 (`400001`) Modicon 寻址。

示例:
```
00001                    # 线圈 0
40001                    # 保持寄存器 0, INT16
40001:float32            # 占用 reg0..reg1, FLOAT32
40001:string[20]         # 占用 reg0..reg9, ASCII 20 字符
40001:int16[5]           # 数组, 占用 reg0..reg4
```

**字节序**: 32/64 位类型字节序由连接级 `ByteOrder` 决定 (`ABCD/BADC/CDAB/DCBA`)。

### EtherNet/IP (Allen-Bradley)

格式: `<TagName>[|<类型>[(<长度>)]]`

冒号 `:` 在 AB 里是程序作用域分隔符 (`Program:Main.Speed`), 所以这里用 `|` 区分类型后缀。

支持的类型别名 (大小写无关):

| 别名                | 数据类型 | 字节数 |
| ------------------- | -------- | ------ |
| `bool`              | BOOL     | 1      |
| `int`, `int16`      | INT      | 2      |
| `dint`, `int32`     | DINT     | 4      |
| `lint`, `int64`     | LINT     | 8      |
| `real`, `float32`   | REAL     | 4      |
| `lreal`, `float64`  | LREAL    | 8      |
| `string[N]`         | STRING   | 88B UDT |
| `<type>[N]`         | 数组     | —      |

省略 `|<类型>` 时默认按 `DINT` (Int32) 解析 — 这是 ControlLogix 上最常见的整数类型。

示例:
```
MyTag                          # 控制器域 DINT
Program:Main.Speed|float32     # 程序域 REAL
Pumps|int16[10]                # INT 数组
Recipe|string[82]              # STRING (AB 默认长度 82)
```

---

## JSON 配置文件

`ConnectionConfigSerializer` 处理 `ConnectionConfigBase` 的多态序列化, 通过 `scheme`
字段判别具体类型:

```json
{
  "Connections": [
    {
      "Name": "PLC1",
      "Config": {
        "Scheme": "modbus-tcp",
        "Host": "192.168.1.10",
        "Port": 502,
        "UnitId": 1,
        "ByteOrder": "ABCD"
      }
    },
    {
      "Name": "PLC2",
      "Config": {
        "Scheme": "eip",
        "Gateway": "192.168.1.20",
        "Path": "1,0",
        "PlcType": "ControlLogix"
      }
    }
  ]
}
```

加载:
```csharp
var file = serializer.LoadFromFile("plc.json");
foreach (var d in file.Connections)
    manager.AddConnection(d.Name, d.Config);
```

支持的 scheme: `modbus-tcp`, `modbus-rtu`, `eip`。

---

## 核心运行时设计

### Tag 通知与节流

`Tag` 实现 `INotifyPropertyChanged`, 在第一次订阅 (`PropertyChanged` 或 `ValueChanged`)
时捕获当前 `SynchronizationContext`。后台读取线程更新值时:

1. **CoV (Change-of-Value)** — 仅在新值与旧值不等时触发事件
2. **Deadband** — 数值类型可设死区, 抖动小于 `Deadband` 不通知
3. **节流** — 默认 33ms (约 30Hz) 最小派发间隔, 防止 UI 被淹没
4. **跨线程派发** — 通过捕获的 SyncContext `Post` 到 UI 线程

### BatchScheduler

把同一连接下的 Tag 按 `ScanRate` 分桶, 每桶到时执行一次批量读取。
用 `SemaphoreSlim.WaitAsync(0)` 抢占, 保证同一连接同时只有一次 IO 在路上,
慢周期不阻塞快周期, 而过载时会自然跳过本轮 (写日志)。

### 重连策略

`ReconnectPolicy` 是指数退避 (默认 1s → 30s 上限), 连接失败后由
`ConnectionManager` 自动重试; 期间 Tag.Quality 会变成 `Bad`。

### 线程模型

- **UI 线程**: 调用 `AddConnection` / `CreateTag` / 读写 Tag
- **后台扫描线程**: `BatchScheduler` 的 Task 循环, 每连接一条
- **IO 串行**: 每个 `IConnection` 内部用 `SemaphoreSlim` 串行化所有读写
- **事件派发**: 经 SyncContext 回到首次订阅时的线程 (通常即 UI)

---

## 扩展: 自定义协议

实现 3 个接口即可:

```csharp
public sealed class MyConfig : ConnectionConfigBase
{
    public override string Scheme => "my-proto";
    public string Host { get; set; } = "";
}

public sealed class MyAddress : ITagAddress { /* ... */ }

public sealed class MyAddressParser : IAddressParser
{
    public string Scheme => "my-proto";
    public bool TryParse(string raw, out ITagAddress? address, out string? error) { /* ... */ }
}

public sealed class MyConnection : IConnection { /* ... */ }

public sealed class MyDriver : IConnectionDriver
{
    public string Scheme => "my-proto";
    public Type ConfigType => typeof(MyConfig);
    public IAddressParser AddressParser { get; } = new MyAddressParser();
    public IConnection CreateConnection(string name, ConnectionConfigBase config, ILoggerFactory loggers)
        => new MyConnection(name, (MyConfig)config, loggers);
}
```

注册:
```csharp
builder.RegisterType<MyDriver>().As<IConnectionDriver>().SingleInstance();
```

或者非 DI:
```csharp
manager.Drivers.Register(new MyDriver());
```

---

## 控件清单

| 程序集                       | 控件             | 用途                                |
| ---------------------------- | ---------------- | ----------------------------------- |
| `XZCommunication.WinForms`   | `TagTextBox`     | 单值显示/输入 (回车写入)            |
|                              | `TagIndicator`   | 圆灯/方灯, 按质量染色               |
|                              | `TagGrid`        | 批量 Tag 列表 (DataGridView)        |
|                              | `ConnectionPanel`| 连接状态 + 重连/计数面板            |
| `XZCommunication.Wpf`        | `TagTextBox`     | 同上, DependencyProperty 实现       |
|                              | `TagIndicator`   | 同上, Shape 渲染                    |
|                              | `TagGrid`        | 同上, 基于 DataGrid                 |
|                              | `ConnectionPanel`| 同上, DispatcherTimer 驱动          |

所有控件都暴露同样的两个核心属性:
- `Manager` — 全局 `IConnectionManager` 实例
- `TagPath` — `"连接名.原生地址"` 字符串

设计态: 控件检测 `LicenseManager.UsageMode` (WinForms) /
`DesignerProperties.GetIsInDesignMode` (WPF), 在 VS / Blend 中不会尝试建立通讯。

---

## 测试

```
dotnet test
```

三个测试项目共 73 个用例, 覆盖:

- **Core**: DriverRegistry, ConnectionManager, Tag CoV/节流, JSON 多态
- **Modbus**: 地址解析 (Modicon 5/6 位, 类型后缀, 区域约束), 编解码 (4 种字节序, 字符串)
- **EthernetIP**: 地址解析 (类型别名, 数组, STRING UDT, Program: 作用域)

`ModbusCodec` 是 internal, 测试程序集通过 `InternalsVisibleTo` 访问。

---

## 依赖

| 项目                              | 目标框架            | 主要依赖                              |
| --------------------------------- | ------------------- | ------------------------------------- |
| Abstractions                      | netstandard2.0      | Microsoft.Bcl.AsyncInterfaces         |
| Core                              | netstandard2.0      | System.Text.Json, MS.Ext.Logging      |
| Extensions.Autofac                | netstandard2.0      | Autofac                               |
| Modbus                            | netstandard2.0      | NModbus, NModbus.Serial               |
| EthernetIP                        | netstandard2.0      | libplctag                             |
| WinForms                          | net8.0-windows      | (System.Windows.Forms)                |
| Wpf                               | net8.0-windows      | (PresentationFramework)               |

netstandard2.0 选择让协议库可以同时被 .NET Framework 4.6.2+ 和 .NET 6/7/8 引用。

---

## 许可

(在此填写许可证信息。)
