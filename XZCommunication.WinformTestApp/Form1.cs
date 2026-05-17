using Autofac;
using XZCommunication.Extensions.Autofac;
using XZCommunication.Modbus;

namespace XZCommunication.WinformTestApp
{
    public partial class Form1 : Form
    {
        public Form1()
        {
            InitializeComponent();
        }

        private void Form1_Load(object sender, EventArgs e)
        {
            ModbusTest();
        }
        IConnectionManager manager;
        private  void ModbusTest()
        {
            var builder = new ContainerBuilder();
            builder.RegisterModule<XZCommunicationModule>();
            builder.RegisterType<ModbusTcpDriver>().As<IConnectionDriver>().SingleInstance();

            var scope = builder.Build();
            manager = scope.Resolve<IConnectionManager>();
            // 添加一条连接
            manager.AddConnection("PLC1", new ModbusTcpConfig
            {
                Host = "127.0.0.1",
                Port = 502,
                UnitId = 1,
                ByteOrder = ByteOrder.ABCD,
            });

            // 创建 Tag (路径格式: "{连接名}.{协议原生地址}")
            var speed = manager.CreateTag("PLC1.40001:int16", "Speed");
            speed.ScanRate = TimeSpan.FromMilliseconds(500);

            // 启动连接 (后台扫描自动开始)
            foreach (var c in manager.Connections) _ = c.ConnectAsync();

            // 订阅值变化
            speed.ValueChanged += (s, e) =>
                Console.WriteLine($"Speed = {e.NewValue} @ {e.Timestamp:HH:mm:ss}");


            ttxt_addr.Manager = manager;
        }

        private void timer1_Tick(object sender, EventArgs e)
        {
            label1.BackColor = manager.GetConnection("PLC1").State switch
            {
                ConnectionState.Connected => Color.Green,
                ConnectionState.Connecting => Color.Orange,
                ConnectionState.Disconnected => Color.Red,
                _ => Color.Gray
            };
        }
    }
}
