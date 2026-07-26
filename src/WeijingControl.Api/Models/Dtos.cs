using System;
using System.Collections.Generic;

namespace WeijingControl.Api.Models.Dto
{
    // ═══════════════════════════════════════════════════════════════
    // 认证 DTO
    // ═══════════════════════════════════════════════════════════════

    /// <summary>登录请求</summary>
    public class LoginRequest
    {
        public string Username { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
    }

    /// <summary>登录响应</summary>
    public class LoginResponse
    {
        public string Token { get; set; } = string.Empty;
        public string UserId { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;
        public string Role { get; set; } = string.Empty;
        public int Level { get; set; }
        public DateTime? ExpiresAt { get; set; }
    }

    /// <summary>修改密码请求</summary>
    public class ChangePasswordRequest
    {
        public string OldPassword { get; set; } = string.Empty;
        public string NewPassword { get; set; } = string.Empty;
    }

    // ═══════════════════════════════════════════════════════════════
    // 设备控制 DTO
    // ═══════════════════════════════════════════════════════════════

    /// <summary>设备控制请求</summary>
    public class DeviceControlRequest
    {
        public string PointId { get; set; } = string.Empty;
        public string Value { get; set; } = string.Empty;
    }

    /// <summary>批量控制请求</summary>
    public class BatchControlRequest
    {
        public List<DeviceControlRequest> Controls { get; set; } = new List<DeviceControlRequest>();
    }

    /// <summary>批量控制结果</summary>
    public class BatchControlResult
    {
        public int Total { get; set; }
        public int Success { get; set; }
        public int Failed { get; set; }
        public List<string> FailedPointIds { get; set; } = new List<string>();
    }

    // ═══════════════════════════════════════════════════════════════
    // 任务调度 DTO
    // ═══════════════════════════════════════════════════════════════

    /// <summary>创建任务请求</summary>
    public class TaskCreateRequest
    {
        public string Name { get; set; } = string.Empty;
        public string TriggerType { get; set; } = "Daily";
        public string TriggerTime { get; set; } = "08:00:00";
        public int[]? Weekdays { get; set; }
        public bool Enabled { get; set; } = true;
        public string HolidayMode { get; set; } = "None";
        public string Creator { get; set; } = "admin";
        public List<TaskActionDto> Actions { get; set; } = new List<TaskActionDto>();
    }

    /// <summary>更新任务请求</summary>
    public class TaskUpdateRequest
    {
        public string Name { get; set; } = string.Empty;
        public string TriggerType { get; set; } = "Daily";
        public string TriggerTime { get; set; } = "08:00:00";
        public int[]? Weekdays { get; set; }
        public bool Enabled { get; set; } = true;
        public string HolidayMode { get; set; } = "None";
        public List<TaskActionDto> Actions { get; set; } = new List<TaskActionDto>();
    }

    /// <summary>任务动作 DTO</summary>
    public class TaskActionDto
    {
        public string PointId { get; set; } = string.Empty;
        public string PointName { get; set; } = string.Empty;
        public string TargetValue { get; set; } = string.Empty;
        public int SortOrder { get; set; }
    }

    // ═══════════════════════════════════════════════════════════════
    // 场景 DTO
    // ═══════════════════════════════════════════════════════════════

    /// <summary>创建场景请求</summary>
    public class SceneCreateRequest
    {
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string TriggerSource { get; set; } = "Manual";
        public bool Enabled { get; set; } = true;
        public string Creator { get; set; } = "admin";
        public List<TaskActionDto> Actions { get; set; } = new List<TaskActionDto>();
    }

    /// <summary>更新场景请求</summary>
    public class SceneUpdateRequest
    {
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string TriggerSource { get; set; } = "Manual";
        public bool Enabled { get; set; } = true;
        public List<TaskActionDto> Actions { get; set; } = new List<TaskActionDto>();
    }

    // ═══════════════════════════════════════════════════════════════
    // ETS 导入 DTO
    // ═══════════════════════════════════════════════════════════════

    /// <summary>ETS 导入请求</summary>
    public class EtsImportRequest
    {
        public string FilePath { get; set; } = string.Empty;
        public string? Password { get; set; }
        public bool ImportDevicePoints { get; set; } = true;
        public bool ImportGroupAddresses { get; set; } = true;
        public string DefaultGatewayId { get; set; } = string.Empty;
    }

    /// <summary>ETS 导入结果</summary>
    public class EtsImportResult
    {
        public int DevicePointCount { get; set; }
        public int GroupAddressCount { get; set; }
        public string EtsVersion { get; set; } = string.Empty;
        public string ProjectName { get; set; } = string.Empty;
        public List<string> Warnings { get; set; } = new List<string>();
    }

    // ═══════════════════════════════════════════════════════════════
    // 日志查询 DTO
    // ═══════════════════════════════════════════════════════════════

    /// <summary>报文日志查询参数</summary>
    public class TelegramQueryParams
    {
        public DateTime? StartTime { get; set; }
        public DateTime? EndTime { get; set; }
        public string? GatewayId { get; set; }
        public string? PointName { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 50;
    }

    /// <summary>审计日志查询参数</summary>
    public class AuditQueryParams
    {
        public string? UserId { get; set; }
        public string? Action { get; set; }
        public DateTime? StartTime { get; set; }
        public DateTime? EndTime { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 50;
    }

    // ═══════════════════════════════════════════════════════════════
    // 能耗查询 DTO
    // ═══════════════════════════════════════════════════════════════

    /// <summary>能耗导出请求</summary>
    public class EnergyExportRequest
    {
        public string Type { get; set; } = "daily"; // daily|monthly|yearly
        public DateTime? Date { get; set; }
        public int? Year { get; set; }
        public int? Month { get; set; }
        public string? Location { get; set; }
    }
}
