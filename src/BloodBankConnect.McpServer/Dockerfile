FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY src/BloodBankConnect.Contracts/BloodBankConnect.Contracts.csproj src/BloodBankConnect.Contracts/
COPY src/BloodBankConnect.McpServer/BloodBankConnect.McpServer.csproj src/BloodBankConnect.McpServer/
RUN dotnet restore src/BloodBankConnect.McpServer/BloodBankConnect.McpServer.csproj
COPY docs/knowledge-base/ docs/knowledge-base/
COPY src/ src/
RUN dotnet publish src/BloodBankConnect.McpServer/BloodBankConnect.McpServer.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_URLS=http://+:8080
ENTRYPOINT ["dotnet", "BloodBankConnect.McpServer.dll"]
