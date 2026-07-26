# =============================================================================
# 蔚境智控 API — 项目内 Dockerfile（用于 docker build 直接引用）
# =============================================================================
# 此文件位于 src/WeijingControl.Api/ 目录下，可直接在项目内执行 docker build。
# 构建上下文需为项目根目录：
#   docker build -f src/WeijingControl.Api/Dockerfile -t weijing-api .
# =============================================================================

# ---------------------------------------------------------------------------
# 阶段 1：构建
# ---------------------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# 拷贝项目文件
COPY WeijingControl.Core/WeijingControl.Core.csproj ../WeijingControl.Core/
COPY WeijingControl.Api/WeijingControl.Api.csproj ./WeijingControl.Api/

WORKDIR /src/WeijingControl.Api
RUN dotnet restore

# 拷贝源码并发布
COPY WeijingControl.Core/ ../WeijingControl.Core/
COPY WeijingControl.Api/ ./

RUN dotnet publish WeijingControl.Api.csproj \
    -c Release \
    -o /app/publish \
    /p:UseAppHost=false \
    --no-restore

# ---------------------------------------------------------------------------
# 阶段 2：运行时
# ---------------------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app

RUN mkdir -p /data

COPY --from=build /app/publish ./

ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_ENVIRONMENT=Docker
ENV DOTNET_RUNNING_IN_CONTAINER=true

EXPOSE 8080

HEALTHCHECK --interval=30s --timeout=10s --start-period=40s --retries=3 \
    CMD curl -f http://localhost:8080/health || exit 1

ENTRYPOINT ["dotnet", "WeijingControl.Api.dll"]
