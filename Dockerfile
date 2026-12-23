# syntax=docker/dockerfile:1

# ---- build ----
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
COPY AdrMcp.slnx .
COPY AdrMcp/AdrMcp.csproj AdrMcp/
RUN dotnet restore AdrMcp/AdrMcp.csproj
COPY .claude/skills/ .claude/skills/
COPY AdrMcp/ AdrMcp/
RUN dotnet publish AdrMcp/AdrMcp.csproj -c Release -o /app

# ---- runtime ----
FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS runtime
WORKDIR /app
COPY --from=build /app .

# ADRs live under /workspace/docs/adr by default; mount your repo at /workspace.
ENV ADR_REPO_ROOT=/workspace
VOLUME ["/workspace"]

# stdio is the default: the MCP client launches this container and speaks over stdin/stdout.
# Streamable HTTP is opt-in (ADR_TRANSPORT=http, ADR_HTTP_URL=http://0.0.0.0:3001).
EXPOSE 3001
ENTRYPOINT ["dotnet", "AdrMcp.dll"]
