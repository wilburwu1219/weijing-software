/**
 * Node-RED 配置文件 — 蔚境智控 v3 商用版
 * 
 * 端口：1880
 * 启用 MQTT 和 HTTP 节点
 * 安全配置：adminAuth 基本结构（生产环境需替换凭据）
 */

module.exports = {
    // ── UI 和运行时设置 ──────────────────────────────────
    uiPort: process.env.PORT || 1880,
    uiHost: "0.0.0.0",

    // ── 安全配置：管理界面认证 ──────────────────────────
    // 生产环境请替换为实际的凭据哈希
    // 使用 node-red-admin admin-hash 命令生成密码哈希
    adminAuth: {
        type: "credentials",
        users: [
            {
                username: "admin",
                password: "$2a$08$zZXbZcoWQHXaKQxYVQXNOOE0QOQOQOQOQOQOQOQOQOQOQOQOQOQOQOQOQOQO",
                permissions: "*"
            }
        ]
    },

    // ── 节点模块配置 ──────────────────────────────────────
    // 启用 MQTT 节点
    mqttReconnectTime: 15000,          // MQTT 重连间隔（毫秒）
    // 启用 HTTP 请求节点
    httpRequestTimeout: 120000,        // HTTP 请求超时（毫秒）

    // ── 流程文件目录 ──────────────────────────────────────
    flowFile: 'flows.json',
    flowFilePretty: true,

    // ── 凭据密钥 ──────────────────────────────────────────
    // 生产环境必须修改此密钥
    credentialSecret: "weijing-control-nodered-secret-2024",

    // ── 用户目录 ──────────────────────────────────────────
    userDir: '/data/nodered/.user',

    // ── 节点目录 ──────────────────────────────────────────
    nodesDir: '/data/nodered/nodes',

    // ── 功能开关 ──────────────────────────────────────────
    functionGlobalContext: {
        // 全局变量 — 可在 function 节点中通过 global.get() 访问
        weijing_api_base: 'http://localhost:5000',
        weijing_jwt: '',  // 运行时设置 JWT 令牌
        mqtt_broker_host: 'localhost',
        mqtt_broker_port: 1883
    },

    // ── 日志配置 ──────────────────────────────────────────
    logging: {
        console: {
            level: "info",
            metrics: false,
            audit: false
        }
    },

    // ── 编辑器主题 ────────────────────────────────────────
    editorTheme: {
        projects: {
            enabled: false
        }
    },

    // ── 外部模块 ──────────────────────────────────────────
    externalModules: {
        autoInstall: true,
        autoInstallRetry: 30,
        palette: {
            allowInstall: true,
            allowUpdate: true,
            allowRemove: true
        },
        modules: {
            allowInstall: true,
            allowRemove: true
        }
    }
};
