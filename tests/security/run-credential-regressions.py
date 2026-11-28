#!/usr/bin/env python3
"""Run the actual credential regressions without the unrelated native media build."""
import argparse
from pathlib import Path
import subprocess
import tempfile
import xml.etree.ElementTree as ET

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("--project-root", type=Path, required=True)
parser.add_argument("--results-directory", type=Path, required=True)
args = parser.parse_args()
root = args.project_root.resolve()
if root != Path(__file__).resolve().parents[2]:
    parser.error("The target must be this desktop repository; no remote targets are supported.")
source = root / "Tests/DesktopCredentialSecurityTests.cs"
if not source.is_file() or source.is_symlink():
    parser.error("The checked-in synthetic regression fixture is required.")

results = args.results_directory.resolve()
results.mkdir(parents=True, exist_ok=True)
with tempfile.TemporaryDirectory(prefix="fireuser-credential-tests-") as scratch:
    harness = Path(scratch)
    project = ET.Element("Project", Sdk="Microsoft.NET.Sdk")
    properties = ET.SubElement(project, "PropertyGroup")
    for key, value in {
        "TargetFramework": "net10.0", "Nullable": "enable", "ImplicitUsings": "enable",
        "IsTestProject": "true", "OutputType": "Exe", "AssemblyName": "UserIdentityDesktop.Tests",
        "EnableDefaultCompileItems": "false",
    }.items():
        ET.SubElement(properties, key).text = value
    items = ET.SubElement(project, "ItemGroup")
    ET.SubElement(items, "ProjectReference", Include=str(root / "Data/UserIdentityDesktop.Data.csproj"))
    ET.SubElement(items, "Compile", Include=str(source))
    manifest = ET.parse(root / "Tests/UserIdentityDesktop.Tests.csproj")
    packages = {"Microsoft.NET.Test.Sdk", "xunit.v3", "xunit.runner.visualstudio"}
    for package in manifest.iter("PackageReference"):
        if package.get("Include") in packages:
            ET.SubElement(items, "PackageReference", **package.attrib)
            packages.remove(package.get("Include"))
    if packages:
        raise SystemExit("The repository's test packages changed; review the harness before running.")
    project_path = harness / "CredentialSecurity.Tests.csproj"
    ET.ElementTree(project).write(project_path, encoding="unicode")
    feed = harness / "empty-offline-feed"
    feed.mkdir()
    # Existing package-cache entries only: these tests never need a network service.
    subprocess.run(["dotnet", "restore", str(project_path), "--source", str(feed)], check=True, timeout=120)
    subprocess.run([
        "dotnet", "test", str(project_path), "-c", "Release", "--no-restore",
        "--logger", "trx;LogFileName=desktop-credentials.trx", "--results-directory", str(results),
    ], check=True, timeout=180)
    counters = ET.parse(results / "desktop-credentials.trx").find(".//{*}Counters")
    if counters is None or int(counters.get("executed", "0")) == 0 or int(counters.get("failed", "0")) != 0:
        raise SystemExit("No passing execution evidence was produced.")
    print("Verified executed synthetic cases:", counters.get("executed"))
