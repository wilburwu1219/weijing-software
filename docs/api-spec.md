# 蔚境智控 v3 — REST API 规范文档

> 版本：3.0.0 | 更新日期：2024-12-01

## 1. 概述

蔚境智控 API 提供完整的 KNX 智能控制 RESTful 接口，涵盖设备管理、网关管理、ETS 导入、任务调度、场景管理、能耗统计、日志查询、用户认证等功能。

### 1.1 基础信息

| 项目 | 值 |
|------|-----|
| Base URL | `http://{host}:5080/api` |
| 协议 | HTTP/HTTPS |
| 数据格式 | JSON (application/json) |
| 字符编码 | UTF-8 |
| 认证方式 | JWT Bearer Token |

### 1.2 统一响应格式

所有 API 返回统一的 `ApiResponse<T>` 结构：

```json
{
    "code": 200,
    "data": { ... },
    "message": "success"
}
```

| 字段 | 类型 | 说明 |
|------|------|------|
| `code` | int | HTTP 状态码（200=成功，400=参数错误，401=未认证，403=无权限，404=未找到，500=服务器错误） |
| `data` | T | 响应数据（可能为 null） |
| `message` | string | 状态描述信息 |

分页响应使用 `ApiResponse<PagedResult<T>>`：

```json
{
    "code": 200,
    "data": {
        "items": [ ... ],
        "totalCount": 100,
        "pageNumber": 1,
        "pageSize": 20
    },
    "message": "success"
}
```

---

## 2. 认证授权

### 2.1 用户登录

```
POST /api/auth/login
```

**请求体：**
```json
{
    "username": "admin",
    "password": "admin123"
}
```

**响应：**
```json
{
    "code": 200,
    "data": {
        "token": "eyJhbGciOiJIUzI1NiIs...",
        "refreshToken": "eyJhbGciOiJIUzI1NiIs...",
        "expiresAt": "2024-12-02T10:00:00Z",
        "user": {
            "id": 1,
            "username": "admin",
            "role": "Admin",
            "level": 0
        }
    },
    "message": "success"
}
```

### 2.2 刷新令牌

```
POST /api/auth/refresh
```

**请求体：**
```json
{
    "refreshToken": "eyJhbGciOiJIUzI1NiIs..."
}
```

### 2.3 获取用户信息

```
GET /api/auth/userinfo
Authorization: Bearer {token}
```

### 2.4 修改密码

```
POST /api/auth/change-password
Authorization: Bearer {token}
```

**请求体：**
```json
{
    "oldPassword": "old123",
    "newPassword": "new456"
}
```

### 2.5 登出

```
POST /api/auth/logout
Authorization: Bearer {token}
```

---

## 3. 设备管理

### 3.1 获取设备列表

```
GET /api/devices?gatewayId={gatewayId}&area={area}&type={type}&keyword={keyword}&page={page}&pageSize={pageSize}
Authorization: Bearer {token}
```

| 参数 | 类型 | 必填 | 说明 |
|------|------|------|------|
| gatewayId | string | 否 | 网关 ID 筛选 |
| area | string | 否 | 区域筛选 |
| type | string | 否 | 设备类型筛选 |
| keyword | string | 否 | 关键词搜索（名称/地址） |
| page | int | 否 | 页码（默认 1） |
| pageSize | int | 否 | 每页数量（默认 20，最大 100） |

### 3.2 获取单个设备

```
GET /api/devices/{id}
Authorization: Bearer {token}
```

### 3.3 创建设备

```
POST /api/devices
Authorization: Bearer {token}
```

**请求体：**
```json
{
    "name": "客厅主灯",
    "deviceType": "Light",
    "controlAddress": "1/0/1",
    "statusAddress": "1/0/2",
    "dpt": "1.001",
    "gatewayId": "gateway-001",
    "area": "一楼",
    "room": "客厅",
    "enabled": true
}
```

### 3.4 更新设备

```
PUT /api/devices/{id}
Authorization: Bearer {token}
```

### 3.5 删除设备

```
DELETE /api/devices/{id}
Authorization: Bearer {token}
```

### 3.6 控制设备

```
POST /api/devices/{id}/control
Authorization: Bearer {token}
```

**请求体：**
```json
{
    "value": "1"
}
```

### 3.7 读取设备状态

```
POST /api/devices/{id}/read
Authorization: Bearer {token}
```

### 3.8 批量控制

```
POST /api/devices/batch-control
Authorization: Bearer {token}
```

**请求体：**
```json
{
    "deviceIds": ["dev-001", "dev-002", "dev-003"],
    "value": "0"
}
```

---

## 4. 网关管理

### 4.1 获取网关列表

```
GET /api/gateways
Authorization: Bearer {token}
```

### 4.2 创建网关

```
POST /api/gateways
Authorization: Bearer {token}
```

**请求体：**
```json
{
    "name": "KNX 网关 1",
    "connectionType": "IPTunnel",
    "connectionString": "192.168.1.100:3671",
    "autoConnect": true,
    "enabled": true
}
```

### 4.3 更新网关

```
PUT /api/gateways/{id}
Authorization: Bearer {token}
```

### 4.4 删除网关

```
DELETE /api/gateways/{id}
Authorization: Bearer {token}
```

### 4.5 连接网关

```
POST /api/gateways/{id}/connect
Authorization: Bearer {token}
```

### 4.6 断开网关

```
POST /api/gateways/{id}/disconnect
Authorization: Bearer {token}
```

### 4.7 全部连接

```
POST /api/gateways/connect-all
Authorization: Bearer {token}
```

---

## 5. ETS 导入

### 5.1 上传 .knxproj 文件

```
POST /api/ets/upload-knxproj
Authorization: Bearer {token}
Content-Type: multipart/form-data
```

| 参数 | 类型 | 必填 | 说明 |
|------|------|------|------|
| file | file | 是 | .knxproj 文件 |

**响应：**
```json
{
    "code": 200,
    "data": {
        "sessionId": "session-uuid",
        "deviceCount": 15,
        "groupAddressCount": 128
    },
    "message": "success"
}
```

### 5.2 上传 knxkeys 文件

```
POST /api/ets/upload-knxkeys
Authorization: Bearer {token}
Content-Type: multipart/form-data
```

| 参数 | 类型 | 必填 | 说明 |
|------|------|------|------|
| file | file | 是 | .knxkeys 文件 |
| password | string | 是 | knxkeys 密码 |
| sessionId | string | 是 | 上一步返回的会话 ID |

### 5.3 预览导入数据

```
GET /api/ets/preview/{sessionId}
Authorization: Bearer {token}
```

### 5.4 执行导入

```
POST /api/ets/import/{sessionId}
Authorization: Bearer {token}
```

**请求体：**
```json
{
    "gatewayId": "gateway-001",
    "importDevices": true,
    "importGroupAddresses": true,
    "overwriteExisting": false
}
```

---

## 6. 任务调度

### 6.1 获取任务列表

```
GET /api/tasks?page={page}&pageSize={pageSize}&enabled={enabled}
Authorization: Bearer {token}
```

### 6.2 创建定时任务

```
POST /api/tasks
Authorization: Bearer {token}
```

**请求体：**
```json
{
    "name": "下班关灯",
    "triggerType": "Daily",
    "triggerTime": "18:00:00",
    "startTimeOfDay": "18:00:00",
    "endTimeOfDay": "18:00:00",
    "daysOfWeek": [1, 2, 3, 4, 5],
    "holidayMode": "SkipOnHoliday",
    "enabled": true,
    "actions": [
        {
            "groupAddress": "1/0/1",
            "dpt": "1.001",
            "value": "0"
        }
    ]
}
```

### 6.3 更新任务

```
PUT /api/tasks/{id}
Authorization: Bearer {token}
```

### 6.4 删除任务

```
DELETE /api/tasks/{id}
Authorization: Bearer {token}
```

### 6.5 立即执行任务

```
POST /api/tasks/{id}/execute
Authorization: Bearer {token}
```

### 6.6 启用/禁用任务

```
POST /api/tasks/{id}/toggle
Authorization: Bearer {token}
```

### 6.7 获取下次触发时间

```
GET /api/tasks/{id}/next-trigger
Authorization: Bearer {token}
```

---

## 7. 场景管理

### 7.1 获取场景列表

```
GET /api/scenes
Authorization: Bearer {token}
```

### 7.2 创建场景

```
POST /api/scenes
Authorization: Bearer {token}
```

**请求体：**
```json
{
    "name": "回家模式",
    "description": "打开客厅灯、空调",
    "triggerType": "Manual",
    "actions": [
        {
            "groupAddress": "1/0/1",
            "dpt": "1.001",
            "value": "1"
        },
        {
            "groupAddress": "2/0/1",
            "dpt": "5.001",
            "value": "50"
        }
    ]
}
```

### 7.3 调用场景

```
POST /api/scenes/{id}/execute
Authorization: Bearer {token}
```

### 7.4 更新场景

```
PUT /api/scenes/{id}
Authorization: Bearer {token}
```

### 7.5 删除场景

```
DELETE /api/scenes/{id}
Authorization: Bearer {token}
```

---

## 8. 能耗统计

### 8.1 获取日能耗统计

```
GET /api/energy/daily?startDate={startDate}&endDate={endDate}&meterId={meterId}&location={location}
Authorization: Bearer {token}
```

### 8.2 获取月能耗统计

```
GET /api/energy/monthly?year={year}&meterId={meterId}
Authorization: Bearer {token}
```

### 8.3 获取年能耗统计

```
GET /api/energy/yearly?startYear={startYear}&endYear={endYear}
Authorization: Bearer {token}
```

### 8.4 获取峰值时段

```
GET /api/energy/peak-hours?date={date}&meterId={meterId}
Authorization: Bearer {token}
```

### 8.5 按区域查询

```
GET /api/energy/by-location?startDate={startDate}&endDate={endDate}
Authorization: Bearer {token}
```

### 8.6 导出报表

```
GET /api/energy/export?reportType={reportType}&startDate={startDate}&endDate={endDate}&meterId={meterId}&location={location}
Authorization: Bearer {token}
```

| 参数 | 类型 | 说明 |
|------|------|------|
| reportType | string | `daily` / `monthly` / `yearly` |
| startDate | string | 开始日期 (yyyy-MM-dd) |
| endDate | string | 结束日期 (yyyy-MM-dd) |
| meterId | string | 电表 ID（可选） |
| location | string | 位置标签（可选） |

**响应：** 文件流 (application/octet-stream)

---

## 9. 日志查询

### 9.1 查询日志

```
GET /api/logs?category={category}&level={level}&keyword={keyword}&startDate={startDate}&endDate={endDate}&page={page}&pageSize={pageSize}
Authorization: Bearer {token}
```

### 9.2 导出日志

```
GET /api/logs/export?category={category}&level={level}&startDate={startDate}&endDate={endDate}
Authorization: Bearer {token}
```

---

## 10. FUXA 管理

### 10.1 获取 FUXA 状态

```
GET /api/fuxa/status
Authorization: Bearer {token}
```

### 10.2 获取 Tag 列表

```
GET /api/fuxa/tags
Authorization: Bearer {token}
```

### 10.3 同步 Tag

```
POST /api/fuxa/sync-tags
Authorization: Bearer {token}
```

### 10.4 连接 FUXA

```
POST /api/fuxa/connect
Authorization: Bearer {token}
```

### 10.5 断开 FUXA

```
POST /api/fuxa/disconnect
Authorization: Bearer {token}
```

---

## 11. 实时推送 (SignalR)

### 11.1 设备状态推送

**Hub 地址：** `/hubs/status`

**客户端方法：** `ReceiveStatusUpdate`

**推送数据：**
```json
{
    "groupAddress": "1/0/1",
    "value": "1",
    "gatewayId": "gateway-001",
    "timestamp": "2024-12-01T10:00:00Z"
}
```

### 11.2 网关状态推送

**Hub 地址：** `/hubs/gateway`

**客户端方法：** `ReceiveGatewayStatus`

**推送数据：**
```json
{
    "gatewayId": "gateway-001",
    "status": "Connected",
    "timestamp": "2024-12-01T10:00:00Z"
}
```

### 11.3 订阅特定设备

```javascript
connection.invoke("SubscribeGroup", "1/0/1");
```

### 11.4 取消订阅

```javascript
connection.invoke("UnsubscribeGroup", "1/0/1");
```

---

## 12. 错误码说明

| 错误码 | 说明 |
|--------|------|
| 200 | 成功 |
| 400 | 请求参数错误 |
| 401 | 未认证或 Token 过期 |
| 403 | 无权限访问 |
| 404 | 资源不存在 |
| 409 | 资源冲突 |
| 500 | 服务器内部错误 |
| 503 | 服务不可用 |

---

## 13. 速率限制

| 角色 | 限制 |
|------|------|
| Admin | 1000 次/分钟 |
| Operator | 500 次/分钟 |
| Viewer | 100 次/分钟 |

超过限制时返回 `429 Too Many Requests`，响应头包含 `Retry-After` 秒数。
