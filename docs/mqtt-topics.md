# 蔚境智控 v3 — MQTT 主题规范文档

> 版本：3.0.0 | 更新日期：2024-12-01

## 1. 概述

蔚境智控通过 MQTT 协议实现 KNX 总线与外部系统（Node-RED、FUXA、第三方平台）的双向数据桥接。

### 1.1 MQTT Broker 信息

| 项目 | 值 |
|------|-----|
| 协议 | MQTT 3.1.1 / 5.0 |
| Broker | Mosquitto 2.0 |
| TCP 端口 | 1883 |
| WebSocket 端口 | 9001 |
| QoS | 1（至少一次） |
| Retain | 状态主题启用 |

### 1.2 主题命名规范

所有主题统一使用 `weijing/` 前缀，采用层级式命名：

```
weijing/{功能域}/{子域}/{标识符}
```

---

## 2. 主题定义

### 2.1 设备状态上报（KNX → MQTT）

**主题格式：**
```
weijing/status/{gatewayId}/{groupAddress}
```

**示例：**
```
weijing/status/gateway-001/1/0/1
```

**Payload 格式：**
```json
{
    "groupAddress": "1/0/1",
    "value": "1",
    "rawValue": "0x01",
    "dpt": "1.001",
    "gatewayId": "gateway-001",
    "deviceName": "客厅主灯",
    "timestamp": "2024-12-01T10:00:00.000Z"
}
```

| 字段 | 类型 | 说明 |
|------|------|------|
| groupAddress | string | KNX 组地址（如 `1/0/1`） |
| value | string | 解码后的值（如 `1` / `0` / `22.5`） |
| rawValue | string | 原始十六进制值 |
| dpt | string | 数据点类型（如 `1.001` / `9.001`） |
| gatewayId | string | 网关 ID |
| deviceName | string | 设备名称 |
| timestamp | string | ISO 8601 时间戳 |

**QoS:** 1  
**Retain:** true（最后状态自动保留）

---

### 2.2 控制指令下发（MQTT → KNX）

**主题格式：**
```
weijing/control/{gatewayId}/{groupAddress}
```

**示例：**
```
weijing/control/gateway-001/1/0/1
```

**Payload 格式：**
```json
{
    "groupAddress": "1/0/1",
    "value": "1",
    "dpt": "1.001",
    "source": "mqtt-client",
    "timestamp": "2024-12-01T10:00:00.000Z"
}
```

| 字段 | 类型 | 必填 | 说明 |
|------|------|------|------|
| groupAddress | string | 是 | KNX 组地址 |
| value | string | 是 | 目标值 |
| dpt | string | 否 | 数据点类型（默认从数据库查找） |
| source | string | 否 | 指令来源标识 |
| timestamp | string | 否 | 发送时间戳 |

**QoS:** 1  
**Retain:** false

> API 服务订阅 `weijing/control/+/+` 和 `weijing/control/+/+/+`，收到消息后转换为 KNX Write 报文发送到总线。

---

### 2.3 能耗数据上报

**主题格式：**
```
weijing/energy/{meterId}
```

**示例：**
```
weijing/energy/meter-001
```

**Payload 格式：**
```json
{
    "meterId": "meter-001",
    "meterName": "一楼总电表",
    "location": "一楼配电间",
    "energy": 12345.67,
    "power": 3.5,
    "voltage": 220.1,
    "current": 15.9,
    "transformRatio": 150,
    "timestamp": "2024-12-01T10:00:00.000Z"
}
```

| 字段 | 类型 | 说明 |
|------|------|------|
| meterId | string | 电表 ID |
| meterName | string | 电表名称 |
| location | string | 安装位置 |
| energy | number | 累计电量（kWh） |
| power | number | 瞬时功率（kW） |
| voltage | number | 电压（V） |
| current | number | 电流（A） |
| transformRatio | int | 变比（电流互感器倍率） |
| timestamp | string | ISO 8601 时间戳 |

**QoS:** 1  
**Retain:** false  
**推送频率:** 每 60 秒

---

### 2.4 系统事件通知

**主题格式：**
```
weijing/event/{eventType}
```

**事件类型：**

| eventType | 说明 |
|-----------|------|
| `gateway_connected` | 网关连接成功 |
| `gateway_disconnected` | 网关断开 |
| `task_triggered` | 定时任务触发 |
| `scene_executed` | 场景执行 |
| `ets_imported` | ETS 导入完成 |
| `alarm_raised` | 告警触发 |
| `alarm_cleared` | 告警清除 |

**Payload 格式（通用）：**
```json
{
    "eventType": "gateway_connected",
    "gatewayId": "gateway-001",
    "message": "KNX 网关已连接",
    "severity": "info",
    "timestamp": "2024-12-01T10:00:00.000Z",
    "details": { ... }
}
```

**severity 取值：** `info` / `warning` / `error` / `critical`

---

### 2.5 网关状态广播

**主题格式：**
```
weijing/gateway/{gatewayId}/status
```

**Payload 格式：**
```json
{
    "gatewayId": "gateway-001",
    "gatewayName": "KNX 网关 1",
    "status": "Connected",
    "connectionType": "IPTunnel",
    "lastConnectedAt": "2024-12-01T09:55:00.000Z",
    "sendCount": 1523,
    "receiveCount": 3842,
    "timestamp": "2024-12-01T10:00:00.000Z"
}
```

**status 取值：** `Connected` / `Disconnected` / `Connecting` / `Error`

**QoS:** 1  
**Retain:** true

---

## 3. 通配符订阅指南

### 3.1 订阅所有设备状态

```
weijing/status/#
```

### 3.2 订阅特定网关的所有设备

```
weijing/status/gateway-001/#
```

### 3.3 订阅所有控制指令

```
weijing/control/#
```

### 3.4 订阅所有能耗数据

```
weijing/energy/#
```

### 3.5 订阅所有系统事件

```
weijing/event/#
```

### 3.6 订阅特定网关状态

```
weijing/gateway/gateway-001/status
```

---

## 4. Node-RED 集成示例

### 4.1 订阅设备状态并转发到 HTTP API

```json
[
    {
        "id": "sub_device_status",
        "type": "mqtt in",
        "topic": "weijing/status/#",
        "qos": 1,
        "datatype": "json"
    },
    {
        "id": "http_forward",
        "type": "http request",
        "method": "POST",
        "url": "http://external-api.example.com/device-status",
        "headers": {
            "Content-Type": "application/json"
        }
    }
]
```

### 4.2 通过 MQTT 控制设备

```json
{
    "topic": "weijing/control/gateway-001/1/0/1",
    "payload": {
        "groupAddress": "1/0/1",
        "value": "1",
        "dpt": "1.001",
        "source": "node-red",
        "timestamp": "2024-12-01T10:00:00.000Z"
    },
    "qos": 1
}
```

---

## 5. DPT 到 MQTT 值类型映射

| DPT | 类型 | MQTT Payload 值示例 | 说明 |
|-----|------|---------------------|------|
| 1.001 | boolean | `"1"` / `"0"` | 开关 |
| 2.001 | 2-bit | `"1"` / `"0"` / `"2"` / `"3"` | 控制 |
| 3.007 | 4-bit | `"dim_up_30%"` | 调光步进 |
| 5.001 | uint8 | `"50"` | 百分比 (0-100) |
| 5.010 | uint8 | `"128"` | 计数值 |
| 9.001 | float16 | `"22.5"` | 温度 (°C) |
| 9.004 | float16 | `"500"` | 照度 (lux) |
| 12.001 | uint32 | `"123456"` | 电流 (mA) |
| 13.001 | int32 | `"-50"` | 有符号数 |
| 14.000 | float32 | `"65.5"` | 通用浮点 |
| 232.600 | 3-byte | `"#FF8800"` | RGB 颜色 |

---

## 6. 安全建议

1. **启用认证**：生产环境启用 Mosquitto 用户名/密码认证
2. **启用 TLS**：使用 8883 端口启用 SSL/TLS 加密传输
3. **ACL 控制**：限制客户端只能订阅/发布授权的主题
4. **QoS 选择**：控制指令使用 QoS 1 确保送达，状态上报可使用 QoS 0 或 1
5. **Retain 策略**：状态主题启用 Retain 确保新客户端能获取最新状态

---

## 7. 兼容性说明

| 特性 | Mosquitto 2.0 | EMQX 5.x | HiveMQ 4.x |
|------|---------------|-----------|-------------|
| MQTT 3.1.1 | ✅ | ✅ | ✅ |
| MQTT 5.0 | ✅ | ✅ | ✅ |
| WebSocket | ✅ | ✅ | ✅ |
| TLS | ✅ | ✅ | ✅ |
| Shared Subscription | ✅ | ✅ | ✅ |
| Topic Alias | ❌ | ✅ | ✅ |

蔚境智控 API 使用 MQTTnet 5.x 客户端库，兼容上述所有主流 MQTT Broker。
