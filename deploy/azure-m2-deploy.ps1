param(
    [Parameter(Mandatory = $true)][string]$ResourceGroup,
    [Parameter(Mandatory = $true)][string]$Location,
    [Parameter(Mandatory = $true)][string]$AcrName,
    [Parameter(Mandatory = $true)][string]$ApimName,
    [Parameter(Mandatory = $true)][string]$PublisherEmail,
    [Parameter(Mandatory = $true)][string]$JwtSigningKey
)

$ErrorActionPreference = "Stop"

Write-Host "1. Creating Resource Group and Azure Container Registry..."
az group create --name $ResourceGroup --location $Location
az acr create --resource-group $ResourceGroup --name $AcrName --sku Basic --admin-enabled true

Write-Host "2. Building & Pushing Microservice Images to ACR..."
az acr build --registry $AcrName --image bloodbank-donor-api:latest --file src/BloodBankConnect.DonorService.Api/Dockerfile .
az acr build --registry $AcrName --image bloodbank-inventory-api:latest --file src/BloodBankConnect.InventoryService.Api/Dockerfile .
az acr build --registry $AcrName --image bloodbank-request-api:latest --file src/BloodBankConnect.RequestService.Api/Dockerfile .
az acr build --registry $AcrName --image bloodbank-gateway:latest --file src/BloodBankConnect.Gateway/Dockerfile .
az acr build --registry $AcrName --image bloodbank-web:latest --file src/BloodBankConnect.Web/Dockerfile .
az acr build --registry $AcrName --image bloodbank-functions:latest --file src/BloodBankConnect.Functions/Dockerfile .

Write-Host "3. Provisioning Azure Service Bus & Azure Cache for Redis..."
$sbNamespace = "sb-bloodbank-$((Get-Random -Maximum 9999))"
az servicebus namespace create --resource-group $ResourceGroup --name $sbNamespace --location $Location --sku Basic
az servicebus queue create --resource-group $ResourceGroup --namespace-name $sbNamespace --name urgent-requests

$redisName = "redis-bloodbank-$((Get-Random -Maximum 9999))"
az redis create --resource-group $ResourceGroup --name $redisName --location $Location --sku Basic --vm-size c0

Write-Host "4. Provisioning App Service Plan & Container Web Apps..."
$planName = "plan-bloodbank-m2"
az appservice plan create --name $planName --resource-group $ResourceGroup --is-linux --sku B1

$acrServer = "$AcrName.azurecr.io"
$apps = @("donor-api", "inventory-api", "request-api", "gateway", "web")
foreach ($app in $apps) {
    $webAppName = "bbc-$app-$((Get-Random -Maximum 9999))"
    az webapp create --resource-group $ResourceGroup --plan $planName --name $webAppName --deployment-container-image-name "$acrServer/bloodbank-${app}:latest"
    az webapp config appsettings set --resource-group $ResourceGroup --name $webAppName --settings Jwt__SigningKey="$JwtSigningKey"
}

Write-Host "5. Publishing APIs through Azure API Management (Consumption)..."
az apim create --resource-group $ResourceGroup --name $ApimName --location $Location --publisher-email $PublisherEmail --publisher-name "BloodBank Connect" --sku-name Consumption
Write-Host "Import OpenAPI specs from /swagger/v1/swagger.json of the Gateway/APIs into APIM '$ApimName' and apply deploy/apim-policy.xml."
