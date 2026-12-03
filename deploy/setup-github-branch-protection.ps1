param(
    [Parameter(Mandatory = $true)][string]$Owner,
    [Parameter(Mandatory = $true)][string]$Repo
)

$ErrorActionPreference = "Stop"

Write-Host "Applying branch protection to $Owner/$Repo (main branch)..."
$payload = @'
{
  "required_status_checks": {
    "strict": true,
    "contexts": ["Build Solution", "Run xUnit Tests"]
  },
  "enforce_admins": true,
  "required_pull_request_reviews": {
    "dismiss_stale_reviews": true,
    "require_code_owner_reviews": true,
    "required_approving_review_count": 1
  },
  "restrictions": null,
  "allow_force_pushes": false,
  "allow_deletions": false
}
'@

$payload | gh api --method PUT "repos/$Owner/$Repo/branches/main/protection" --input -
Write-Host "Branch protection enabled on 'main' (PR reviews + CI checks required)."
