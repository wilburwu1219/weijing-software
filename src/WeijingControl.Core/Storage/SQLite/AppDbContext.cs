using Microsoft.EntityFrameworkCore;
using WeijingControl.Core.Storage.SQLite.Entities;

namespace WeijingControl.Core.Storage.SQLite
{
    /// <summary>
    /// EF Core DbContext —— 蔚境智控 SQLite 数据库上下文。
    /// 包含 12 个实体表的 DbSet 和完整的 Fluent API 模型配置。
    /// </summary>
    public class AppDbContext : DbContext
    {
        /// <summary>
        /// 构造函数，通过 DI 注入 DbContextOptions。
        /// </summary>
        /// <param name="options">DbContext 配置选项（由 AddDbContext 注册）。</param>
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
        {
        }

        // === 12 个 DbSet ===

        /// <summary>用户表</summary>
        public DbSet<UserEntity> Users { get; set; } = null!;

        /// <summary>角色表</summary>
        public DbSet<RoleEntity> Roles { get; set; } = null!;

        /// <summary>网关配置表</summary>
        public DbSet<GatewayEntity> Gateways { get; set; } = null!;

        /// <summary>设备点位表</summary>
        public DbSet<DevicePointEntity> DevicePoints { get; set; } = null!;

        /// <summary>定时任务表</summary>
        public DbSet<ScheduleTaskEntity> ScheduleTasks { get; set; } = null!;

        /// <summary>任务动作表</summary>
        public DbSet<TaskActionEntity> TaskActions { get; set; } = null!;

        /// <summary>场景表</summary>
        public DbSet<SceneEntity> Scenes { get; set; } = null!;

        /// <summary>场景动作表</summary>
        public DbSet<SceneActionEntity> SceneActions { get; set; } = null!;

        /// <summary>电表配置表</summary>
        public DbSet<EnergyMeterEntity> EnergyMeters { get; set; } = null!;

        /// <summary>节假日表</summary>
        public DbSet<HolidayEntity> Holidays { get; set; } = null!;

        /// <summary>页面权限表</summary>
        public DbSet<PagePermissionEntity> PagePermissions { get; set; } = null!;

        /// <summary>审计日志表</summary>
        public DbSet<AuditLogEntity> AuditLogs { get; set; } = null!;

        /// <summary>
        /// 模型创建 —— 定义全部实体映射关系、主键、索引、外键和约束。
        /// </summary>
        /// <param name="modelBuilder">模型构建器。</param>
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // ===== users =====
            modelBuilder.Entity<UserEntity>(entity =>
            {
                entity.ToTable("users");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).HasMaxLength(64);
                entity.Property(e => e.Username).IsRequired().HasMaxLength(128);
                entity.Property(e => e.PasswordHash).HasMaxLength(256);
                entity.Property(e => e.RoleId).HasMaxLength(64);
                entity.Property(e => e.AreaRestriction).HasMaxLength(512);
                entity.Property(e => e.Phone).HasMaxLength(32);
                entity.Property(e => e.CreatedAt).HasMaxLength(64);
                entity.Property(e => e.LastLoginAt).HasMaxLength(64);
                entity.HasIndex(e => e.Username).IsUnique();
            });

            // ===== roles =====
            modelBuilder.Entity<RoleEntity>(entity =>
            {
                entity.ToTable("roles");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).HasMaxLength(64);
                entity.Property(e => e.Name).IsRequired().HasMaxLength(64);
                entity.Property(e => e.Description).HasMaxLength(256);
            });

            // ===== gateways =====
            modelBuilder.Entity<GatewayEntity>(entity =>
            {
                entity.ToTable("gateways");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).HasMaxLength(64);
                entity.Property(e => e.Name).IsRequired().HasMaxLength(128);
                entity.Property(e => e.IpAddress).IsRequired().HasMaxLength(64);
                entity.Property(e => e.ConnectionMode).HasMaxLength(32);
                entity.Property(e => e.LocalIp).HasMaxLength(64);
                entity.Property(e => e.LoadBalanceStrategy).HasMaxLength(32);
                entity.Property(e => e.CreatedAt).HasMaxLength(64);
                entity.HasIndex(e => e.IpAddress);
            });

            // ===== device_points =====
            modelBuilder.Entity<DevicePointEntity>(entity =>
            {
                entity.ToTable("device_points");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).HasMaxLength(64);
                entity.Property(e => e.Name).IsRequired().HasMaxLength(128);
                entity.Property(e => e.DeviceType).HasMaxLength(32);
                entity.Property(e => e.ControlAddress).HasMaxLength(32);
                entity.Property(e => e.StatusAddress).HasMaxLength(32);
                entity.Property(e => e.DptType).HasMaxLength(64);
                entity.Property(e => e.Area).HasMaxLength(128);
                entity.Property(e => e.Room).HasMaxLength(128);
                entity.Property(e => e.FloorId).HasMaxLength(64);
                entity.Property(e => e.LocationPath).HasMaxLength(256);
                entity.Property(e => e.GatewayId).HasMaxLength(64);
                entity.Property(e => e.EtsDeviceId).HasMaxLength(64);
                entity.Property(e => e.Unit).HasMaxLength(32);
                // MetadataJson 存 TEXT，无长度限制
                entity.Property(e => e.MetadataJson);
                entity.HasIndex(e => e.GatewayId);
                entity.HasIndex(e => e.ControlAddress);
                entity.HasIndex(e => e.LocationPath);
            });

            // ===== schedule_tasks =====
            modelBuilder.Entity<ScheduleTaskEntity>(entity =>
            {
                entity.ToTable("schedule_tasks");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).HasMaxLength(64);
                entity.Property(e => e.Name).IsRequired().HasMaxLength(128);
                entity.Property(e => e.TriggerType).HasMaxLength(32);
                entity.Property(e => e.TriggerTime).HasMaxLength(32);
                entity.Property(e => e.WeekdaysJson);
                entity.Property(e => e.HolidayMode).HasMaxLength(32);
                entity.Property(e => e.Creator).HasMaxLength(64);
                entity.Property(e => e.RepeatRule).HasMaxLength(128);
                entity.Property(e => e.QuartzJobName).HasMaxLength(128);
                entity.Property(e => e.QuartzJobGroup).HasMaxLength(128);
                entity.Property(e => e.CreatedAt).HasMaxLength(64);
                entity.HasIndex(e => e.Enabled);
            });

            // ===== task_actions =====
            modelBuilder.Entity<TaskActionEntity>(entity =>
            {
                entity.ToTable("task_actions");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).HasMaxLength(64);
                entity.Property(e => e.TaskId).IsRequired().HasMaxLength(64);
                entity.Property(e => e.PointId).HasMaxLength(64);
                entity.Property(e => e.PointName).HasMaxLength(128);
                entity.Property(e => e.TargetValue).HasMaxLength(256);
                entity.HasIndex(e => e.TaskId);
            });

            // ===== scenes =====
            modelBuilder.Entity<SceneEntity>(entity =>
            {
                entity.ToTable("scenes");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).HasMaxLength(64);
                entity.Property(e => e.Name).IsRequired().HasMaxLength(128);
                entity.Property(e => e.Description).HasMaxLength(256);
                entity.Property(e => e.TriggerSource).HasMaxLength(32);
                entity.Property(e => e.Creator).HasMaxLength(64);
                entity.Property(e => e.CreatedAt).HasMaxLength(64);
                entity.HasIndex(e => e.Enabled);
            });

            // ===== scene_actions =====
            modelBuilder.Entity<SceneActionEntity>(entity =>
            {
                entity.ToTable("scene_actions");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).HasMaxLength(64);
                entity.Property(e => e.SceneId).IsRequired().HasMaxLength(64);
                entity.Property(e => e.PointId).HasMaxLength(64);
                entity.Property(e => e.PointName).HasMaxLength(128);
                entity.Property(e => e.TargetValue).HasMaxLength(256);
                entity.HasIndex(e => e.SceneId);
            });

            // ===== energy_meters =====
            modelBuilder.Entity<EnergyMeterEntity>(entity =>
            {
                entity.ToTable("energy_meters");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).HasMaxLength(64);
                entity.Property(e => e.PointId).HasMaxLength(64);
                entity.Property(e => e.MeterId).HasMaxLength(64);
                entity.Property(e => e.Location).HasMaxLength(128);
                entity.Property(e => e.DeviceType).HasMaxLength(32);
                entity.HasIndex(e => e.PointId);
            });

            // ===== holidays =====
            modelBuilder.Entity<HolidayEntity>(entity =>
            {
                entity.ToTable("holidays");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).HasMaxLength(64);
                entity.Property(e => e.Date).IsRequired().HasMaxLength(32);
                entity.Property(e => e.Name).HasMaxLength(128);
                entity.Property(e => e.HolidayType).HasMaxLength(32);
                entity.Property(e => e.Region).HasMaxLength(64);
                entity.HasIndex(e => e.Date);
            });

            // ===== page_permissions =====
            modelBuilder.Entity<PagePermissionEntity>(entity =>
            {
                entity.ToTable("page_permissions");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).HasMaxLength(64);
                entity.Property(e => e.RoleId).IsRequired().HasMaxLength(64);
                entity.Property(e => e.PageKey).IsRequired().HasMaxLength(64);
                entity.HasIndex(e => e.RoleId);
            });

            // ===== audit_logs =====
            modelBuilder.Entity<AuditLogEntity>(entity =>
            {
                entity.ToTable("audit_logs");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).HasMaxLength(64);
                entity.Property(e => e.UserId).HasMaxLength(64);
                entity.Property(e => e.Action).HasMaxLength(64);
                entity.Property(e => e.Target).HasMaxLength(128);
                entity.Property(e => e.Detail);
                entity.Property(e => e.IpAddress).HasMaxLength(64);
                entity.Property(e => e.CreatedAt).HasMaxLength(64);
                entity.HasIndex(e => e.UserId);
                entity.HasIndex(e => e.CreatedAt);
            });
        }
    }
}
