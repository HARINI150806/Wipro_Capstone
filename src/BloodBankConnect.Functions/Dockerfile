FROM mcr.microsoft.com/azure-functions/dotnet-isolated:4-dotnet-isolated8.0 AS base
WORKDIR /home/site/wwwroot
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY src/BloodBankConnect.Contracts/BloodBankConnect.Contracts.csproj src/BloodBankConnect.Contracts/
COPY src/BloodBankConnect.Functions/BloodBankConnect.Functions.csproj src/BloodBankConnect.Functions/
RUN dotnet restore src/BloodBankConnect.Functions/BloodBankConnect.Functions.csproj
COPY src/ src/
RUN dotnet publish src/BloodBankConnect.Functions/BloodBankConnect.Functions.csproj -c Release -o /home/site/wwwroot

FROM base AS final
WORKDIR /home/site/wwwroot
COPY --from=build /home/site/wwwroot .
ENV AzureWebJobsScriptRoot=/home/site/wwwroot \
    AzureFunctionsJobHost__Logging__Console__IsEnabled=true
