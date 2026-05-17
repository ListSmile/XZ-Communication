namespace XZCommunication.Modbus;

/// <summary>Modbus 四大区域。</summary>
public enum ModbusArea
{
    /// <summary>线圈, FC1/5/15, 0xxxx, 可读可写 bit。</summary>
    Coil,
    /// <summary>离散输入, FC2, 1xxxx, 只读 bit。</summary>
    DiscreteInput,
    /// <summary>输入寄存器, FC4, 3xxxx, 只读 16-bit。</summary>
    InputRegister,
    /// <summary>保持寄存器, FC3/6/16, 4xxxx, 可读可写 16-bit。</summary>
    HoldingRegister,
}
