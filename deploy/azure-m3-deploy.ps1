param(
    [Parameter(Mandatory = $true)][string]$ResourceGroup,
    [Parameter(Mandatory = $true)][string]$Location,
    [Parameter(Mandatory = $true)][string]$KeyVaultName,
    [Parameter(Mandatory = $true)][string]$AppConfigName,
    [Parameter(Mandatory = $true)][string]$DonorDbConnection,
    [Parameter(Mandatory = $true)][string]$InventoryDbConnection,
    [Parameter(Mandatory = $true)][string]$RequestDbConnection,
    [Parameter(Mandatory = $true)][string]$RedisConnection,
    [Parameter(Mandatory = $true)][string]$ServiceBusConnection,
    [Parameter(Mandatory = $true)][string]$JwtSigningKey,
    [Parameter(Mandatory = $true)][string]$SmsApiKey,
    [Parameter(Mandatory = $true)][string[]]$WebAppNames
)

$ErrorActionPreference = "Stop"

Write-Host "1. Creating Azure Key Vault with RBAC authorization..."
az keyvault create --name $KeyVaultName --resource-group $ResourceGroup --location $Location --enable-rbac-authorization true

Write-Host "2. Storing Connection Strings, JWT Key, Service Bus Key, and SMS Key in Key Vault..."
az keyvault secret set --vault-name $KeyVaultName --name "ConnectionStrings--DonorDb" --value $DonorDbConnection | Out-Null
az keyvault secret set --vault-name $KeyVaultName --name "ConnectionStrings--InventoryDb" --value $InventoryDbConnection | Out-Null
az keyvault secret set --vault-name $KeyVaultName --name "ConnectionStrings--RequestDb" --value $RequestDbConnection | Out-Null
az keyvault secret set --vault-name $KeyVaultName --name "ConnectionStrings--Redis" --value $RedisConnection | Out-Null
az keyvault secret set --vault-name $KeyVaultName --name "ServiceBus--ConnectionString" --value $ServiceBusConnection | Out-Null
az keyvault secret set --vault-name $KeyVaultName --name "Jwt--SigningKey" --value $JwtSigningKey | Out-Null
az keyvault secret set --vault-name $KeyVaultName --name "Sms--ApiKey" --value $SmsApiKey | Out-Null

Write-Host "3. Creating Azure App Configuration with Shared Settings & SmsAlerts Feature Flag..."
az appconfig create --name $AppConfigName --resource-group $ResourceGroup --location $Location --sku Standard
az appconfig kv set --name $AppConfigName --key "Jwt:Issuer" --value "BloodBankConnect" --yes | Out-Null
az appconfig kv set --name $AppConfigName --key "Jwt:Audience" --value "BloodBankConnect.Clients" --yes | Out-Null
az appconfig kv set --name $AppConfigName --key "BloodBank:NearExpiryDays" --value "7" --yes | Out-Null
az appconfig feature set --name $AppConfigName --feature "SmsAlerts" --yes | Out-Null
az appconfig feature enable --name $AppConfigName --feature "SmsAlerts" --yes | Out-Null

$kvId = az keyvault show --name $KeyVaultName --resource-group $ResourceGroup --query id -o tsv
$acId = az appconfig show --name $AppConfigName --resource-group $ResourceGroup --query id -o tsv
$kvUri = "https://$KeyVaultName.vault.azure.net/"
$acEndpoint = "https://$AppConfigName.azconfig.io"

Write-Host "4. Enabling System-Assigned Managed Identity and RBAC Roles for App Services..."
foreach ($appName in $WebAppNames) {
    $principalId = az webapp identity assign --name $appName --resource-group $ResourceGroup --query principalId -o tsv
    az role assignment create --assignee $principalId --role "Key Vault Secrets User" --scope $kvId | Out-Null
    az role assignment create --assignee $principalId --role "App Configuration Data Reader" --scope $acId | Out-Null

    az webapp config appsettings set --name $appName --resource-group $ResourceGroup --settings `
        KeyVault__VaultUri="$kvUri" `
        AppConfiguration__Endpoint="$acEndpoint" | Out-Null
}

Write-Host "Milestone 3 Cloud Security & Configuration setup complete."
