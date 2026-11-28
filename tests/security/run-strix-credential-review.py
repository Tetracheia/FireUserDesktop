#!/usr/bin/env python3
"""Bounded source-only Strix review of the desktop credential boundary."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import shutil
import signal
import subprocess
import tempfile
import uuid

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("--project-root", type=Path, required=True)
parser.add_argument("--config", type=Path, required=True, help="Existing private Strix provider configuration")
args = parser.parse_args()
root = args.project_root.resolve()
if root != Path(__file__).resolve().parents[2]:
    parser.error("The target must be this desktop repository; remote targets are prohibited.")
config = args.config.resolve(strict=True)
subprocess.run(["strix", "--version"], check=True, timeout=10)
artifact = Path(tempfile.mkdtemp(prefix="fireuser-credential-review-"))
target = artifact / "desktop-credentials"
target.mkdir()
fingerprints = {}
for name in ["Data/ConfigurationService.cs", "Data/AuthService.cs", "Core/Abstractions/ServiceContracts.cs",
             "Service/UserService.cs", "Service/ChatService.cs", "Service/CollaborationApi.MeetingRealtime.cs",
             "Tests/DesktopCredentialSecurityTests.cs"]:
    source = root / name
    if not source.is_file() or source.is_symlink():
        raise SystemExit("Expected regular source file missing: " + name)
    destination = target / name
    destination.parent.mkdir(parents=True, exist_ok=True)
    shutil.copyfile(source, destination)
    fingerprints[name] = hashlib.sha256(destination.read_bytes()).hexdigest()
if shutil.which("getenforce") and subprocess.check_output(["getenforce"], text=True).strip() == "Enforcing":
    subprocess.run(["chcon", "-Rt", "container_file_t", str(target)], check=True, timeout=10)
network = "fireuser-credential-review-" + uuid.uuid4().hex[:12]
subprocess.run(["podman", "network", "create", "--internal", network], check=True, timeout=15)
process = None
try:
    details = json.loads(subprocess.check_output(["podman", "network", "inspect", network], text=True, timeout=10))
    if len(details) != 1 or not details[0].get("internal"):
        raise SystemExit("Sandbox network is not internal; refusing to scan.")
    environment = os.environ.copy()
    environment.update({"STRIX_DOCKER_SANDBOX_NETWORK": network, "STRIX_SANDBOX_MEM_LIMIT": "2g",
                        "STRIX_SANDBOX_CPUS": "2", "STRIX_SANDBOX_PIDS_LIMIT": "256"})
    instruction = (
        "Authorized defensive SOURCE-ONLY review of sanitized desktop credential files and SignalR callers. "
        "Single root agent; no nested delegation, network, downloads, real accounts, native device/input actions or source edits. "
        "Try to substantiate residual plaintext credential persistence, insecure origin acceptance, credential transfer across server changes, "
        "stale login/refresh after logout, late logout clearing a newer session, and an old SignalR connection obtaining a newer server's credential. Inspect exact paths and counterevidence. "
        "Synthetic regression source is included; do not claim it executed in this container. No .NET SDK is supplied. "
        "No MFA, new crypto or host-compromise guarantees. Preserve interfaces and unlimited attachment streaming. "
        "Report actual source evidence, unconfirmed hypotheses, coverage and gaps. Finish before18turns/6minutes."
    )
    print("Raw reports retained outside the repository:", artifact, flush=True)
    process = subprocess.Popen([
        "strix", "--config", str(config), "-n", "-t", str(target), "--scope-mode", "full",
        "--scan-mode", "deep", "--max-turns", "18", "--instruction", instruction,
    ], cwd=artifact, env=environment)
    try:
        result = process.wait(timeout=360)
    except subprocess.TimeoutExpired:
        process.send_signal(signal.SIGINT)
        try:
            process.wait(timeout=15)
        except subprocess.TimeoutExpired:
            process.kill()
            process.wait(timeout=10)
        raise SystemExit("Incomplete: source review exceeded the six-minute limit.")
    runs = list((artifact / "strix_runs").glob("*/run.json"))
    if len(runs) != 1 or json.loads(runs[0].read_text()).get("status") != "completed":
        raise SystemExit("Incomplete: inspect retained run metadata and errors.")
    if any(not (target / name).is_file() or hashlib.sha256((target / name).read_bytes()).hexdigest() != digest
           for name, digest in fingerprints.items()):
        raise SystemExit("Incomplete: a scanned source file was modified; inspect retained artifacts.")
    if result not in (0, 2):
        raise SystemExit(result)
    raise SystemExit(result)
finally:
    if process is not None and process.poll() is None:
        process.kill()
        process.wait(timeout=10)
    # Only containers attached to this invocation's private, random network are removed.
    containers = subprocess.check_output(["podman", "ps", "-aq", "--filter", "network=" + network], text=True, timeout=10).split()
    if containers:
        subprocess.run(["podman", "rm", "-f", *containers], check=True, timeout=20)
    subprocess.run(["podman", "network", "rm", network], check=True, timeout=15)
