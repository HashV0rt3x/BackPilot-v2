import requests
import sys

file_name = sys.argv[1]
scan_type = ''

if file_name == 'gitleaks.json':
    scan_type = 'Gitleaks Scan'
elif file_name == 'njsscan.sarif':
    scan_type = 'SARIF'
elif file_name == 'semgrep.json':
    scan_type = 'Semgrep JSON Report'



headers = {
    "Authorization": "Token fc31c92231169b713e389387773598084b72a2a1"
}

url = "https://dojo.utc.uz/api/v2/import-scan/"

data = {
    "active": True,
    "verified": True,
    "scan_type": scan_type,
    "minimum_severity": "Low",
    "engagement": 1
}

with open(file_name, "rb") as f:
    files = {"file": f}
    response = requests.post(url, headers=headers, data=data, files=files)

if response.status_code == 201:
    print("✅ Scan results imported successfully")
else:
    print(f"❌ Failed to import scan results ({response.status_code}): {response.text}")