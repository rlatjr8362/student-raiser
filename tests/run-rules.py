"""Compile the selected pure C# rules with .NET 8+, without Unity or game assets."""
from pathlib import Path
import json
import os
import shutil
import subprocess
from xml.sax.saxutils import escape

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / '.test-output'
OUT.mkdir(exist_ok=True)
dotnet = os.environ.get('DOTNET_EXE') or shutil.which('dotnet')
if not dotnet:
    raise SystemExit('Install .NET SDK 8+ or set DOTNET_EXE to its executable.')
env = dict(os.environ, DOTNET_NOLOGO='1', DOTNET_CLI_TELEMETRY_OPTOUT='1')
cases = {
    'priority': ['src/StudentRaiser/Assets/Scripts/Domain/Combat/RunUpgradeCard.cs',
                 'src/StudentRaiser/Assets/Scripts/Domain/Combat/RunPriorityOrder.cs',
                 'tests/PriorityOrderTests.cs'],
    'account-policy': ['src/StudentRaiser/Assets/Scripts/Infrastructure/Accounts/AccountSyncPolicy.cs',
                       'tests/AccountSyncPolicyTests.cs'],
}
results = []
for name, files in cases.items():
    folder = OUT/name
    folder.mkdir(exist_ok=True)
    project = folder/'Rules.csproj'
    project.write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup>'
        '<TargetFramework>net8.0</TargetFramework><OutputType>Exe</OutputType>'
        '<EnableDefaultCompileItems>false</EnableDefaultCompileItems>'
        '</PropertyGroup><ItemGroup>' + ''.join('<Compile Include="' + escape(str(ROOT/p))
        + '" />' for p in files) + '</ItemGroup></Project>', encoding='utf-8')
    run = subprocess.run([dotnet, 'run', '--project', str(project), '--configuration', 'Release'],
        cwd=ROOT, env=env, check=True, text=True, encoding='utf-8', capture_output=True)
    print(run.stdout.strip())
    results.append({'name': name, 'output': run.stdout.strip(), 'exit_code': run.returncode})
(OUT/'rules-results.json').write_text(json.dumps(results, indent=2), encoding='utf-8')
