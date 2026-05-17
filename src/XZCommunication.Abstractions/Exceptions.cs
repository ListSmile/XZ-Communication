using System;

namespace XZCommunication;

/// <summary>XZCommunication 所有异常的基类。</summary>
public class XZCommunicationException : Exception
{
    /// <summary>创建无消息的基础通讯异常。</summary>
    public XZCommunicationException() { }
    /// <summary>创建带消息的基础通讯异常。</summary>
    public XZCommunicationException(string message) : base(message) { }
    /// <summary>创建带内部异常的基础通讯异常。</summary>
    public XZCommunicationException(string message, Exception innerException) : base(message, innerException) { }
}

/// <summary>连接、网络、断线相关错误。</summary>
public class ConnectionException : XZCommunicationException
{
    public string? ConnectionName { get; }

    /// <summary>创建连接异常。</summary>
    public ConnectionException(string message, string? connectionName = null)
        : base(message)
    {
        ConnectionName = connectionName;
    }

    /// <summary>创建带内部异常的连接异常。</summary>
    public ConnectionException(string message, Exception innerException, string? connectionName = null)
        : base(message, innerException)
    {
        ConnectionName = connectionName;
    }
}

/// <summary>协议报文错误、解析失败、PLC 返回的功能码错误等。</summary>
public class ProtocolException : XZCommunicationException
{
    /// <summary>协议层错误码 (如 Modbus 异常码), 可为 null。</summary>
    public int? ProtocolErrorCode { get; }

    /// <summary>创建协议异常。</summary>
    public ProtocolException(string message, int? protocolErrorCode = null)
        : base(message)
    {
        ProtocolErrorCode = protocolErrorCode;
    }

    /// <summary>创建带内部异常的协议异常。</summary>
    public ProtocolException(string message, Exception innerException, int? protocolErrorCode = null)
        : base(message, innerException)
    {
        ProtocolErrorCode = protocolErrorCode;
    }
}

/// <summary>Tag 相关错误: 地址非法、类型不匹配、Tag 不存在等。</summary>
public class TagException : XZCommunicationException
{
    public string? TagName { get; }
    public string? Address { get; }

    /// <summary>创建 Tag 异常。</summary>
    public TagException(string message, string? tagName = null, string? address = null)
        : base(message)
    {
        TagName = tagName;
        Address = address;
    }

    /// <summary>创建带内部异常的 Tag 异常。</summary>
    public TagException(string message, Exception innerException, string? tagName = null, string? address = null)
        : base(message, innerException)
    {
        TagName = tagName;
        Address = address;
    }
}

/// <summary>读写超时。继承自 XZCommunicationException 以与本库的异常体系一致。</summary>
public class CommunicationTimeoutException : XZCommunicationException
{
    public TimeSpan Elapsed { get; }

    /// <summary>创建超时异常并记录已耗时。</summary>
    public CommunicationTimeoutException(string message, TimeSpan elapsed)
        : base(message)
    {
        Elapsed = elapsed;
    }
}
