#!/usr/bin/env python3
"""
VFX-Forge Independent Unity 6 Batchmode Runner & Zero-Residual Guardian.

Responsibilities:
1. Run Unity 6000.3.24f1 in headless -batchmode -quit against vfx-forge/UnityProject.
2. Parse Unity log strictly for C# compiler errors, Shader compile errors, and fatal exceptions.
3. Encode captured 20fps PNG sequences into crisp H.264 MP4s via imageio_ffmpeg + 2x3 keyframe contact sheets.
4. Guarantee zero residual Unity.exe processes tied ONLY to vfx-forge\\UnityProject (never killing unrelated Unity processes).
"""

from __future__ import annotations

import argparse
import json
import os
import re
import subprocess
import sys
import time
from pathlib import Path
from typing import Dict, List, Tuple

import imageio_ffmpeg
from PIL import Image, ImageDraw

DEFAULT_UNITY_EXE = Path(r"E:\workwork\steamgamework\unit\6000.3.24f1\Editor\Unity.exe")
FORGE_ROOT = Path(__file__).resolve().parent.parent
DEFAULT_PROJECT_PATH = FORGE_ROOT / "UnityProject"
DEFAULT_OUTPUT_DIR = FORGE_ROOT / "Reports" / "phase2a_smoke"


def find_project_unity_pids(project_path: Path) -> List[Tuple[int, str]]:
    """Return (pid, commandline) for Unity.exe processes referencing ONLY this project_path."""
    norm_target = str(project_path.resolve()).lower().replace("/", "\\")
    ps_cmd = (
        "Get-CimInstance Win32_Process -Filter \"Name='Unity.exe'\" | "
        "Select-Object ProcessId, CommandLine | ConvertTo-Json -Compress"
    )
    proc = subprocess.run(
        ["powershell", "-NoProfile", "-Command", ps_cmd],
        capture_output=True,
        text=True,
        encoding="utf-8",
        errors="replace",
    )
    raw = proc.stdout.strip()
    if not raw:
        return []
    try:
        parsed = json.loads(raw)
    except json.JSONDecodeError:
        return []
    if isinstance(parsed, dict):
        parsed = [parsed]

    matches: List[Tuple[int, str]] = []
    for item in parsed:
        pid = int(item.get("ProcessId", 0))
        cmdline = str(item.get("CommandLine") or "")
        if norm_target in cmdline.lower().replace("/", "\\"):
            matches.append((pid, cmdline))
    return matches


def cleanup_project_unity_processes(project_path: Path) -> List[int]:
    """Terminate ONLY Unity.exe processes belonging to this exact project_path."""
    killed: List[int] = []
    for pid, _ in find_project_unity_pids(project_path):
        subprocess.run(
            ["taskkill", "/PID", str(pid), "/F", "/T"],
            capture_output=True,
            text=True,
        )
        killed.append(pid)
    if killed:
        time.sleep(1.0)
    return killed


def parse_unity_log(log_path: Path) -> Dict[str, object]:
    if not log_path.exists():
        return {
            "log_exists": False,
            "csharp_errors": [],
            "shader_errors": [],
            "script_compile_failed": True,
            "other_errors": ["Unity log file was not created."],
        }

    text = log_path.read_text(encoding="utf-8", errors="replace")
    lines = text.splitlines()

    csharp_errors: List[str] = []
    shader_errors: List[str] = []
    other_errors: List[str] = []

    cs_pat = re.compile(r"\berror\s+CS\d+:", re.IGNORECASE)
    shader_pat = re.compile(r"Shader error in\s+'[^']+'|Compilation failed.*shader", re.IGNORECASE)
    fatal_pat = re.compile(
        r"(Scripts have compiler errors|Aborting batchmode due to failure|executeMethod method .* threw exception|NullReferenceException|MissingReferenceException)",
        re.IGNORECASE,
    )

    for line in lines:
        s = line.strip()
        if not s:
            continue
        if cs_pat.search(s):
            csharp_errors.append(s)
        elif shader_pat.search(s):
            shader_errors.append(s)
        elif fatal_pat.search(s):
            other_errors.append(s)

    return {
        "log_exists": True,
        "csharp_error_count": len(csharp_errors),
        "csharp_errors": csharp_errors[:30],
        "shader_error_count": len(shader_errors),
        "shader_errors": shader_errors[:30],
        "fatal_error_count": len(other_errors),
        "fatal_errors": other_errors[:30],
    }


def encode_mp4_from_frames(frames_dir: Path, mp4_path: Path, fps: int = 20) -> bool:
    pngs = sorted(frames_dir.glob("frame_*.png"))
    if not pngs:
        return False

    ffmpeg_exe = imageio_ffmpeg.get_ffmpeg_exe()
    pattern = str(frames_dir / "frame_%04d.png")
    cmd = [
        ffmpeg_exe,
        "-y",
        "-framerate",
        str(fps),
        "-i",
        pattern,
        "-c:v",
        "libx264",
        "-pix_fmt",
        "yuv420p",
        "-crf",
        "18",
        "-movflags",
        "+faststart",
        str(mp4_path),
    ]
    res = subprocess.run(cmd, capture_output=True, text=True)
    return res.returncode == 0 and mp4_path.exists() and mp4_path.stat().st_size > 0


def build_contact_sheet(frames_dir: Path, out_png: Path, cols: int = 3, rows: int = 2) -> bool:
    pngs = sorted(frames_dir.glob("frame_*.png"))
    if not pngs:
        return False

    total = len(pngs)
    slots = cols * rows
    indices = [min(total - 1, round(i * (total - 1) / max(1, slots - 1))) for i in range(slots)]

    sample_img = Image.open(pngs[0]).convert("RGB")
    tw, th = 480, int(480 * sample_img.height / max(1, sample_img.width))
    sheet = Image.new("RGB", (tw * cols, th * rows), (18, 18, 22))
    draw = ImageDraw.Draw(sheet)

    for slot_idx, frame_idx in enumerate(indices):
        im = Image.open(pngs[frame_idx]).convert("RGB").resize((tw, th), Image.Resampling.LANCZOS)
        r = slot_idx // cols
        c = slot_idx % cols
        x0, y0 = c * tw, r * th
        sheet.paste(im, (x0, y0))
        label = f"f{frame_idx:02d} (t={frame_idx / 20.0:.2f}s)"
        draw.rectangle([x0 + 6, y0 + 6, x0 + 165, y0 + 28], fill=(0, 0, 0))
        draw.text((x0 + 12, y0 + 10), label, fill=(245, 245, 245))

    sheet.save(out_png)
    return True


def main() -> int:
    parser = argparse.ArgumentParser(description="VFX-Forge Unity 6 Batchmode Runner")
    parser.add_argument("--unity-exe", type=Path, default=DEFAULT_UNITY_EXE)
    parser.add_argument("--project-path", type=Path, default=DEFAULT_PROJECT_PATH)
    parser.add_argument("--output-dir", type=Path, default=DEFAULT_OUTPUT_DIR)
    parser.add_argument("--execute-method", type=str, default="VFXForge.Editor.Layer8.VfxBatchCaptureRunner.RunPhase2ASmoke")
    parser.add_argument("--timeout-sec", type=int, default=600)
    parser.add_argument("--keep-frames", action="store_true", help="Keep raw frame_*.png folders after MP4 encoding")
    args = parser.parse_args()

    unity_exe = args.unity_exe.resolve()
    project_path = args.project_path.resolve()
    output_dir = args.output_dir.resolve()
    output_dir.mkdir(parents=True, exist_ok=True)
    log_path = output_dir / "unity_batchmode.log"

    if not unity_exe.exists():
        print(json.dumps({"error": f"Unity executable not found: {unity_exe}"}, ensure_ascii=False))
        return 2

    # Ensure clean pre-state for this project only
    pre_pids = find_project_unity_pids(project_path)
    if pre_pids:
        cleanup_project_unity_processes(project_path)

    cmd = [
        str(unity_exe),
        "-batchmode",
        "-quit",
        "-projectPath",
        str(project_path),
        "-executeMethod",
        args.execute_method,
        "-vfxOutputDir",
        str(output_dir),
        "-logFile",
        str(log_path),
    ]

    t0 = time.time()
    timed_out = False
    return_code = -1

    try:
        proc = subprocess.run(cmd, timeout=args.timeout_sec)
        return_code = proc.returncode
    except subprocess.TimeoutExpired:
        timed_out = True
        cleanup_project_unity_processes(project_path)

    elapsed = round(time.time() - t0, 2)

    # Post-run zero-residual verification (strictly scoped to this project path)
    residual_before_clean = find_project_unity_pids(project_path)
    if residual_before_clean:
        cleanup_project_unity_processes(project_path)
    residual_after = find_project_unity_pids(project_path)

    log_summary = parse_unity_log(log_path)

    # Encode MP4s & contact sheets if smoke report exists, or inspect Phase 2B full-spectrum report
    smoke_report_path = output_dir / "phase2a_smoke_report.json"
    phase2b_report_path = output_dir / "phase2b_fullspectrum_budget.json"
    encoded_videos: List[Dict[str, object]] = []
    smoke_report = None
    phase2b_report = None

    if phase2b_report_path.exists():
        phase2b_report = json.loads(phase2b_report_path.read_text(encoding="utf-8"))

    if smoke_report_path.exists():
        smoke_report = json.loads(smoke_report_path.read_text(encoding="utf-8"))
        for cap in smoke_report.get("captures", []):
            case_id = cap["caseId"]
            fps = int(cap.get("fps", 20))
            frames_dir = Path(cap["framesDirectory"])
            mp4_path = output_dir / f"{case_id}_20fps.mp4"
            sheet_path = output_dir / f"{case_id}_contact_sheet.png"

            mp4_ok = encode_mp4_from_frames(frames_dir, mp4_path, fps=fps)
            sheet_ok = build_contact_sheet(frames_dir, sheet_path)

            encoded_videos.append(
                {
                    "caseId": case_id,
                    "mp4": str(mp4_path) if mp4_ok else None,
                    "mp4_bytes": mp4_path.stat().st_size if mp4_ok else 0,
                    "contact_sheet": str(sheet_path) if sheet_ok else None,
                    "budget_verdict": cap.get("budgetVerdict"),
                    "pink_materials": cap.get("pinkMaterialCount"),
                }
            )

            if mp4_ok and not args.keep_frames:
                for p in frames_dir.glob("*.png"):
                    p.unlink(missing_ok=True)
                try:
                    frames_dir.rmdir()
                except OSError:
                    pass

    runner_summary = {
        "unity_exe": str(unity_exe),
        "project_path": str(project_path),
        "return_code": return_code,
        "timed_out": timed_out,
        "elapsed_seconds": elapsed,
        "residual_project_unity_processes": len(residual_after),
        "log_path": str(log_path),
        "log_audit": log_summary,
        "smoke_report_path": str(smoke_report_path) if smoke_report_path.exists() else None,
        "phase2b_report_path": str(phase2b_report_path) if phase2b_report_path.exists() else None,
        "phase2b_overview": {
            "totalMaterialsAudited": phase2b_report.get("totalMaterialsAudited"),
            "pinkMaterialsFound": phase2b_report.get("pinkMaterialsFound"),
            "totalShadersAudited": phase2b_report.get("totalShadersAudited"),
            "shaderErrorsFound": phase2b_report.get("shaderErrorsFound"),
            "consoleErrorsDuringRun": phase2b_report.get("consoleErrorsDuringRun"),
            "heroRecipesPassedLayer4": phase2b_report.get("heroRecipesPassedLayer4"),
            "heroRecipesPassedLayer7": phase2b_report.get("heroRecipesPassedLayer7"),
            "styleRecipesPassedLayer4": phase2b_report.get("styleRecipesPassedLayer4"),
            "styleRecipesPassedLayer7": phase2b_report.get("styleRecipesPassedLayer7"),
            "allRequiredGatesPassed": phase2b_report.get("allRequiredGatesPassed"),
        } if phase2b_report else None,
        "smoke_overview": {
            "totalMaterialsAudited": smoke_report.get("totalMaterialsAudited") if smoke_report else None,
            "pinkMaterialsFound": smoke_report.get("pinkMaterialsFound") if smoke_report else None,
            "totalShadersAudited": smoke_report.get("totalShadersAudited") if smoke_report else None,
            "shaderErrorsFound": smoke_report.get("shaderErrorsFound") if smoke_report else None,
            "urpDepthOpaqueHdrVerified": smoke_report.get("urpDepthOpaqueHdrVerified") if smoke_report else None,
            "novaDistortionFeatureActive": smoke_report.get("novaDistortionFeatureActive") if smoke_report else None,
            "layer3CrossFamilyRejectPassed": smoke_report.get("layer3CrossFamilyRejectPassed") if smoke_report else None,
            "layer4SpatialLockValidatorPassed": smoke_report.get("layer4SpatialLockValidatorPassed") if smoke_report else None,
            "consoleErrorsDuringCapture": smoke_report.get("consoleErrorsDuringCapture") if smoke_report else None,
        } if smoke_report else None,
        "encoded_videos": encoded_videos,
    }

    summary_out = output_dir / "runner_summary.json"
    summary_out.write_text(json.dumps(runner_summary, indent=2, ensure_ascii=False), encoding="utf-8")
    print(json.dumps(runner_summary, indent=2, ensure_ascii=False))

    report_ok = False
    if phase2b_report is not None:
        report_ok = (
            phase2b_report.get("pinkMaterialsFound", 1) == 0
            and phase2b_report.get("shaderErrorsFound", 1) == 0
            and phase2b_report.get("consoleErrorsDuringRun", 1) == 0
            and bool(phase2b_report.get("allRequiredGatesPassed", False))
        )
    elif smoke_report is not None:
        report_ok = (
            smoke_report.get("pinkMaterialsFound", 1) == 0
            and smoke_report.get("shaderErrorsFound", 1) == 0
        )

    ok = (
        return_code == 0
        and not timed_out
        and len(residual_after) == 0
        and log_summary.get("csharp_error_count", 1) == 0
        and log_summary.get("shader_error_count", 1) == 0
        and report_ok
    )
    return 0 if ok else 1


if __name__ == "__main__":
    sys.exit(main())
