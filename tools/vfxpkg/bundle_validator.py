#!/usr/bin/env python3
"""OpenVFX v1.0 .vfxbundle validator (zero third-party heavy deps: stdlib + NumPy).

Validates:
1. vfx_spec.v1.json against docs/schemas/vfx_spec.v1.schema.json
2. Registry compliance (styleProfile, supportedStyles, shaderContract)
3. Cross-reference integrity (materials -> textures, layers -> meshes/materials)
4. Curve monotonicity & timing sanity
5. Physical presence and deep structural integrity of referenced assets:
   - Wavefront .obj (v/vt/vn/f, zero NaN/Inf, unit normals, valid indices)
   - glTF 2.0 binary .glb (header, JSON/BIN chunks, POSITION/NORMAL/TEXCOORD_0/indices)
   - Standard .png (signature, IHDR dimensions/color type, CRC32, IEND)
"""

from __future__ import annotations

import argparse
import json
import math
import os
import re
import struct
import sys
import zlib
from dataclasses import dataclass, field
from pathlib import Path
from typing import Any, Dict, List, Optional, Tuple

import numpy as np

if __package__ in (None, ""):
    sys.path.insert(0, str(Path(__file__).resolve().parent.parent))

from vfxpkg import SHADER_CONTRACTS, STYLE_PROFILES

SCHEMA_VERSION_EXPECTED = "openvfx.spec/1.0"
DEFAULT_SCHEMA_REL = Path("docs") / "schemas" / "vfx_spec.v1.schema.json"

GLB_MAGIC = 0x46546C67  # b"glTF"
GLB_VERSION = 2
GLB_CHUNK_JSON = 0x4E4F534A  # b"JSON"
GLB_CHUNK_BIN = 0x004E4942   # b"BIN\0"

GLTF_COMPONENT_DTYPES: Dict[int, np.dtype] = {
    5120: np.dtype("<i1"),
    5121: np.dtype("<u1"),
    5122: np.dtype("<i2"),
    5123: np.dtype("<u2"),
    5125: np.dtype("<u4"),
    5126: np.dtype("<f4"),
}

GLTF_TYPE_COUNTS: Dict[str, int] = {
    "SCALAR": 1,
    "VEC2": 2,
    "VEC3": 3,
    "VEC4": 4,
    "MAT2": 4,
    "MAT3": 9,
    "MAT4": 16,
}

PNG_SIGNATURE = b"\x89PNG\r\n\x1a\n"
PNG_VALID_COLOR_TYPES = {
    0: {1, 2, 4, 8, 16},  # Grayscale
    2: {8, 16},           # RGB
    3: {1, 2, 4, 8},      # Indexed
    4: {8, 16},           # Grayscale + Alpha
    6: {8, 16},           # RGBA
}


@dataclass
class ValidationReport:
    bundle_dir: str
    passed: bool = True
    errors: List[str] = field(default_factory=list)
    warnings: List[str] = field(default_factory=list)
    mesh_stats: Dict[str, Dict[str, Any]] = field(default_factory=dict)
    texture_stats: Dict[str, Dict[str, Any]] = field(default_factory=dict)

    def add_error(self, msg: str) -> None:
        self.errors.append(msg)
        self.passed = False

    def add_warning(self, msg: str) -> None:
        self.warnings.append(msg)

    def to_dict(self) -> Dict[str, Any]:
        return {
            "bundleDir": self.bundle_dir,
            "passed": self.passed,
            "errorCount": len(self.errors),
            "warningCount": len(self.warnings),
            "errors": self.errors,
            "warnings": self.warnings,
            "meshes": self.mesh_stats,
            "textures": self.texture_stats,
        }


# ---------------------------------------------------------------------------
# Lightweight JSON Schema (Draft 2020-12 subset) validator — zero dependencies
# ---------------------------------------------------------------------------

def _is_number(val: Any) -> bool:
    return isinstance(val, (int, float)) and not isinstance(val, bool)


def _is_integer(val: Any) -> bool:
    return isinstance(val, int) and not isinstance(val, bool)


def _resolve_ref(root_schema: Dict[str, Any], ref: str) -> Dict[str, Any]:
    if not ref.startswith("#/"):
        raise ValueError(f"Unsupported external $ref: {ref}")
    node: Any = root_schema
    for token in ref[2:].split("/"):
        token = token.replace("~1", "/").replace("~0", "~")
        node = node[token]
    return node


def validate_against_schema(
    instance: Any,
    schema: Dict[str, Any],
    root_schema: Optional[Dict[str, Any]] = None,
    path: str = "$",
) -> List[str]:
    """Validate a JSON value against a JSON Schema document."""
    if root_schema is None:
        root_schema = schema

    errors: List[str] = []

    if "$ref" in schema:
        resolved = _resolve_ref(root_schema, schema["$ref"])
        return validate_against_schema(instance, resolved, root_schema, path)

    if "oneOf" in schema:
        matches = 0
        branch_errors: List[List[str]] = []
        for sub in schema["oneOf"]:
            sub_errs = validate_against_schema(instance, sub, root_schema, path)
            if not sub_errs:
                matches += 1
            else:
                branch_errors.append(sub_errs)
        if matches != 1:
            errors.append(
                f"{path}: expected to match exactly 1 oneOf branch, matched {matches}"
            )
        return errors

    if "const" in schema and instance != schema["const"]:
        errors.append(f"{path}: expected constant {schema['const']!r}, got {instance!r}")

    if "enum" in schema and instance not in schema["enum"]:
        errors.append(f"{path}: value {instance!r} not in allowed enum {schema['enum']}")

    expected_type = schema.get("type")
    if expected_type is not None:
        type_ok = (
            (expected_type == "object" and isinstance(instance, dict))
            or (expected_type == "array" and isinstance(instance, list))
            or (expected_type == "string" and isinstance(instance, str))
            or (expected_type == "number" and _is_number(instance))
            or (expected_type == "integer" and _is_integer(instance))
            or (expected_type == "boolean" and isinstance(instance, bool))
            or (expected_type == "null" and instance is None)
        )
        if not type_ok:
            errors.append(
                f"{path}: expected type '{expected_type}', got {type(instance).__name__}"
            )
            return errors

    if isinstance(instance, str):
        if "minLength" in schema and len(instance) < schema["minLength"]:
            errors.append(f"{path}: string length {len(instance)} < minLength {schema['minLength']}")
        if "maxLength" in schema and len(instance) > schema["maxLength"]:
            errors.append(f"{path}: string length {len(instance)} > maxLength {schema['maxLength']}")
        if "pattern" in schema and re.search(schema["pattern"], instance) is None:
            errors.append(f"{path}: string {instance!r} does not match pattern {schema['pattern']!r}")

    if _is_number(instance):
        if not math.isfinite(float(instance)):
            errors.append(f"{path}: non-finite number {instance!r}")
        if "minimum" in schema and instance < schema["minimum"]:
            errors.append(f"{path}: value {instance} < minimum {schema['minimum']}")
        if "exclusiveMinimum" in schema and instance <= schema["exclusiveMinimum"]:
            errors.append(f"{path}: value {instance} <= exclusiveMinimum {schema['exclusiveMinimum']}")
        if "maximum" in schema and instance > schema["maximum"]:
            errors.append(f"{path}: value {instance} > maximum {schema['maximum']}")

    if isinstance(instance, list):
        if "minItems" in schema and len(instance) < schema["minItems"]:
            errors.append(f"{path}: array length {len(instance)} < minItems {schema['minItems']}")
        if "maxItems" in schema and len(instance) > schema["maxItems"]:
            errors.append(f"{path}: array length {len(instance)} > maxItems {schema['maxItems']}")
        if schema.get("uniqueItems"):
            seen: List[Any] = []
            for item in instance:
                if item in seen:
                    errors.append(f"{path}: duplicate item {item!r} violates uniqueItems")
                    break
                seen.append(item)
        item_schema = schema.get("items")
        if isinstance(item_schema, dict):
            for idx, item in enumerate(instance):
                errors.extend(
                    validate_against_schema(item, item_schema, root_schema, f"{path}[{idx}]")
                )

    if isinstance(instance, dict):
        for req in schema.get("required", []):
            if req not in instance:
                errors.append(f"{path}: missing required property '{req}'")
        props = schema.get("properties", {})
        addl = schema.get("additionalProperties", True)
        for key, val in instance.items():
            child_path = f"{path}.{key}"
            if key in props:
                errors.extend(validate_against_schema(val, props[key], root_schema, child_path))
            elif addl is False:
                errors.append(f"{path}: unexpected additional property '{key}'")
            elif isinstance(addl, dict):
                errors.extend(validate_against_schema(val, addl, root_schema, child_path))

    return errors


# ---------------------------------------------------------------------------
# Asset validators: PNG, Wavefront OBJ, glTF 2.0 GLB
# ---------------------------------------------------------------------------

def validate_png_file(path: Path) -> Tuple[List[str], List[str], Dict[str, Any]]:
    errors: List[str] = []
    warnings: List[str] = []
    stats: Dict[str, Any] = {"path": str(path)}

    if not path.is_file():
        return [f"PNG file not found: {path}"], warnings, stats

    data = path.read_bytes()
    if len(data) < 33 or data[:8] != PNG_SIGNATURE:
        return [f"Invalid PNG signature in {path}"], warnings, stats

    offset = 8
    seen_ihdr = False
    seen_iend = False
    width = height = bit_depth = color_type = 0

    while offset + 12 <= len(data):
        length = struct.unpack(">I", data[offset : offset + 4])[0]
        chunk_type = data[offset + 4 : offset + 8]
        chunk_start = offset + 8
        chunk_end = chunk_start + length
        crc_end = chunk_end + 4
        if crc_end > len(data):
            errors.append(f"PNG truncated chunk {chunk_type!r} in {path}")
            break

        chunk_data = data[chunk_start:chunk_end]
        expected_crc = struct.unpack(">I", data[chunk_end:crc_end])[0]
        actual_crc = zlib.crc32(chunk_type + chunk_data) & 0xFFFFFFFF
        if expected_crc != actual_crc:
            errors.append(f"PNG CRC mismatch in chunk {chunk_type!r} of {path}")

        if chunk_type == b"IHDR":
            if length != 13:
                errors.append(f"PNG IHDR length must be 13, got {length} in {path}")
            else:
                width, height, bit_depth, color_type, comp, filt, interlace = struct.unpack(
                    ">IIBBBBB", chunk_data
                )
                seen_ihdr = True
                if width <= 0 or height <= 0:
                    errors.append(f"PNG invalid dimensions {width}x{height} in {path}")
                if color_type not in PNG_VALID_COLOR_TYPES or bit_depth not in PNG_VALID_COLOR_TYPES[color_type]:
                    errors.append(
                        f"PNG unsupported color_type={color_type} bit_depth={bit_depth} in {path}"
                    )
                if comp != 0 or filt != 0 or interlace not in (0, 1):
                    errors.append(f"PNG invalid compression/filter/interlace flags in {path}")
        elif chunk_type == b"IEND":
            seen_iend = True
            break

        offset = crc_end

    if not seen_ihdr:
        errors.append(f"PNG missing IHDR chunk in {path}")
    if not seen_iend:
        errors.append(f"PNG missing IEND chunk in {path}")

    stats.update(
        {
            "width": width,
            "height": height,
            "bitDepth": bit_depth,
            "colorType": color_type,
            "bytes": len(data),
        }
    )
    return errors, warnings, stats


def validate_obj_file(path: Path) -> Tuple[List[str], List[str], Dict[str, Any]]:
    errors: List[str] = []
    warnings: List[str] = []
    stats: Dict[str, Any] = {"path": str(path), "format": "obj"}

    if not path.is_file():
        return [f"OBJ file not found: {path}"], warnings, stats

    positions: List[Tuple[float, float, float]] = []
    uvs: List[Tuple[float, float]] = []
    normals: List[Tuple[float, float, float]] = []
    tri_count = 0
    faces_with_uv = 0
    faces_with_normal = 0

    try:
        text = path.read_text(encoding="utf-8")
    except Exception as exc:
        return [f"Failed to read OBJ {path}: {exc}"], warnings, stats

    for line_no, raw_line in enumerate(text.splitlines(), start=1):
        line = raw_line.strip()
        if not line or line.startswith("#"):
            continue
        parts = line.split()
        tag = parts[0]
        try:
            if tag == "v":
                if len(parts) < 4:
                    errors.append(f"{path}:{line_no}: malformed vertex 'v'")
                    continue
                positions.append((float(parts[1]), float(parts[2]), float(parts[3])))
            elif tag == "vt":
                if len(parts) < 3:
                    errors.append(f"{path}:{line_no}: malformed texcoord 'vt'")
                    continue
                uvs.append((float(parts[1]), float(parts[2])))
            elif tag == "vn":
                if len(parts) < 4:
                    errors.append(f"{path}:{line_no}: malformed normal 'vn'")
                    continue
                normals.append((float(parts[1]), float(parts[2]), float(parts[3])))
            elif tag == "f":
                verts = parts[1:]
                if len(verts) < 3:
                    errors.append(f"{path}:{line_no}: face with fewer than 3 vertices")
                    continue
                n_pos, n_uv, n_norm = len(positions), len(uvs), len(normals)
                has_uv = True
                has_norm = True
                for tok in verts:
                    comps = tok.split("/")
                    vi = int(comps[0])
                    if vi < 0:
                        vi = n_pos + vi + 1
                    if vi < 1 or vi > n_pos:
                        errors.append(f"{path}:{line_no}: vertex index {comps[0]} out of range (1..{n_pos})")
                    if len(comps) >= 2 and comps[1] != "":
                        ti = int(comps[1])
                        if ti < 0:
                            ti = n_uv + ti + 1
                        if ti < 1 or ti > n_uv:
                            errors.append(f"{path}:{line_no}: UV index {comps[1]} out of range (1..{n_uv})")
                    else:
                        has_uv = False
                    if len(comps) >= 3 and comps[2] != "":
                        ni = int(comps[2])
                        if ni < 0:
                            ni = n_norm + ni + 1
                        if ni < 1 or ni > n_norm:
                            errors.append(f"{path}:{line_no}: normal index {comps[2]} out of range (1..{n_norm})")
                    else:
                        has_norm = False
                tri_count += len(verts) - 2
                if has_uv:
                    faces_with_uv += 1
                if has_norm:
                    faces_with_normal += 1
        except ValueError as exc:
            errors.append(f"{path}:{line_no}: parse error: {exc}")

    if len(positions) < 3:
        errors.append(f"{path}: fewer than 3 vertices ({len(positions)})")
    if tri_count < 1:
        errors.append(f"{path}: zero faces found")
    if len(uvs) == 0 or faces_with_uv == 0:
        errors.append(f"{path}: missing UV coordinates (vt)")
    if len(normals) == 0 or faces_with_normal == 0:
        errors.append(f"{path}: missing vertex normals (vn)")

    if positions:
        pos_arr = np.asarray(positions, dtype=np.float64)
        if not np.all(np.isfinite(pos_arr)):
            errors.append(f"{path}: non-finite (NaN/Inf) vertex positions detected")
    if uvs:
        uv_arr = np.asarray(uvs, dtype=np.float64)
        if not np.all(np.isfinite(uv_arr)):
            errors.append(f"{path}: non-finite (NaN/Inf) UV coordinates detected")
    if normals:
        nrm_arr = np.asarray(normals, dtype=np.float64)
        if not np.all(np.isfinite(nrm_arr)):
            errors.append(f"{path}: non-finite (NaN/Inf) normals detected")
        else:
            lens = np.linalg.norm(nrm_arr, axis=1)
            min_len = float(lens.min())
            max_len = float(lens.max())
            if min_len < 0.95 or max_len > 1.05:
                errors.append(
                    f"{path}: normals not unit-normalized (length range [{min_len:.4f}, {max_len:.4f}])"
                )

    stats.update(
        {
            "vertices": len(positions),
            "uvs": len(uvs),
            "normals": len(normals),
            "triangles": tri_count,
            "bytes": path.stat().st_size,
        }
    )
    return errors, warnings, stats


def _read_gltf_accessor(
    gltf: Dict[str, Any], bin_chunk: bytes, accessor_index: int
) -> np.ndarray:
    acc = gltf["accessors"][accessor_index]
    bv = gltf["bufferViews"][acc["bufferView"]]
    dtype = GLTF_COMPONENT_DTYPES[acc["componentType"]]
    num_comps = GLTF_TYPE_COUNTS[acc["type"]]
    count = acc["count"]
    byte_offset = bv.get("byteOffset", 0) + acc.get("byteOffset", 0)
    byte_stride = bv.get("byteStride")
    elem_size = dtype.itemsize * num_comps

    if byte_stride is None or byte_stride == elem_size:
        end = byte_offset + count * elem_size
        if end > len(bin_chunk):
            raise ValueError(f"Accessor {accessor_index} exceeds BIN chunk size ({end} > {len(bin_chunk)})")
        arr = np.frombuffer(bin_chunk, dtype=dtype, count=count * num_comps, offset=byte_offset)
        return arr.reshape((count, num_comps)) if num_comps > 1 else arr.copy()

    # Strided read
    out = np.empty((count, num_comps), dtype=dtype)
    for i in range(count):
        start = byte_offset + i * byte_stride
        if start + elem_size > len(bin_chunk):
            raise ValueError(f"Strided accessor {accessor_index} exceeds BIN chunk size")
        out[i] = np.frombuffer(bin_chunk, dtype=dtype, count=num_comps, offset=start)
    return out if num_comps > 1 else out[:, 0]


def validate_glb_file(path: Path) -> Tuple[List[str], List[str], Dict[str, Any]]:
    errors: List[str] = []
    warnings: List[str] = []
    stats: Dict[str, Any] = {"path": str(path), "format": "glb"}

    if not path.is_file():
        return [f"GLB file not found: {path}"], warnings, stats

    data = path.read_bytes()
    if len(data) < 20:
        return [f"GLB file too small ({len(data)} bytes): {path}"], warnings, stats

    magic, version, total_length = struct.unpack_from("<III", data, 0)
    if magic != GLB_MAGIC:
        return [f"GLB invalid magic 0x{magic:08X} (expected 0x{GLB_MAGIC:08X}) in {path}"], warnings, stats
    if version != GLB_VERSION:
        errors.append(f"GLB unsupported version {version} (expected {GLB_VERSION}) in {path}")
    if total_length != len(data):
        errors.append(f"GLB header length {total_length} != file size {len(data)} in {path}")

    offset = 12
    json_chunk: Optional[bytes] = None
    bin_chunk: Optional[bytes] = None
    chunk_idx = 0

    while offset + 8 <= len(data):
        chunk_len, chunk_type = struct.unpack_from("<II", data, offset)
        if chunk_len % 4 != 0:
            errors.append(f"GLB chunk {chunk_idx} length {chunk_len} not 4-byte aligned in {path}")
        chunk_start = offset + 8
        chunk_end = chunk_start + chunk_len
        if chunk_end > len(data):
            errors.append(f"GLB chunk {chunk_idx} overruns file end in {path}")
            break
        chunk_payload = data[chunk_start:chunk_end]
        if chunk_idx == 0:
            if chunk_type != GLB_CHUNK_JSON:
                errors.append(f"GLB first chunk must be JSON, got 0x{chunk_type:08X} in {path}")
            else:
                json_chunk = chunk_payload
        elif chunk_type == GLB_CHUNK_BIN and bin_chunk is None:
            bin_chunk = chunk_payload
        offset = chunk_end
        chunk_idx += 1

    if json_chunk is None:
        return errors + [f"GLB missing JSON chunk in {path}"], warnings, stats
    if bin_chunk is None:
        return errors + [f"GLB missing BIN chunk in {path}"], warnings, stats

    try:
        gltf = json.loads(json_chunk.decode("utf-8").rstrip("\x00 "))
    except Exception as exc:
        return errors + [f"GLB JSON chunk decode failed in {path}: {exc}"], warnings, stats

    if gltf.get("asset", {}).get("version") != "2.0":
        errors.append(f"GLB asset.version must be '2.0' in {path}")

    meshes = gltf.get("meshes", [])
    if not meshes:
        errors.append(f"GLB contains no meshes in {path}")
        return errors, warnings, stats

    total_verts = 0
    total_tris = 0
    has_color = False

    for m_idx, mesh in enumerate(meshes):
        for p_idx, prim in enumerate(mesh.get("primitives", [])):
            attrs = prim.get("attributes", {})
            mode = prim.get("mode", 4)
            if mode != 4:
                warnings.append(f"GLB mesh[{m_idx}].prim[{p_idx}] mode={mode} (non-TRIANGLES)")

            if "POSITION" not in attrs:
                errors.append(f"GLB mesh[{m_idx}].prim[{p_idx}] missing POSITION")
                continue
            if "NORMAL" not in attrs:
                errors.append(f"GLB mesh[{m_idx}].prim[{p_idx}] missing NORMAL")
            if "TEXCOORD_0" not in attrs:
                errors.append(f"GLB mesh[{m_idx}].prim[{p_idx}] missing TEXCOORD_0")

            try:
                pos = _read_gltf_accessor(gltf, bin_chunk, attrs["POSITION"])
                if not np.all(np.isfinite(pos)):
                    errors.append(f"GLB {path}: non-finite POSITION values")
                v_count = pos.shape[0]
                total_verts += v_count

                # Verify POSITION min/max bounds against accessor metadata
                pos_acc = gltf["accessors"][attrs["POSITION"]]
                if "min" in pos_acc and "max" in pos_acc and v_count > 0:
                    real_min = pos.min(axis=0)
                    real_max = pos.max(axis=0)
                    if not np.allclose(real_min, pos_acc["min"], atol=1e-4):
                        errors.append(f"GLB {path}: POSITION accessor min mismatch")
                    if not np.allclose(real_max, pos_acc["max"], atol=1e-4):
                        errors.append(f"GLB {path}: POSITION accessor max mismatch")

                if "NORMAL" in attrs:
                    nrm = _read_gltf_accessor(gltf, bin_chunk, attrs["NORMAL"])
                    if nrm.shape[0] != v_count:
                        errors.append(f"GLB {path}: NORMAL count {nrm.shape[0]} != POSITION count {v_count}")
                    if not np.all(np.isfinite(nrm)):
                        errors.append(f"GLB {path}: non-finite NORMAL values")
                    else:
                        lens = np.linalg.norm(nrm.astype(np.float64), axis=1)
                        if float(lens.min()) < 0.95 or float(lens.max()) > 1.05:
                            errors.append(
                                f"GLB {path}: normals not unit-normalized [{lens.min():.4f}, {lens.max():.4f}]"
                            )

                if "TEXCOORD_0" in attrs:
                    uv = _read_gltf_accessor(gltf, bin_chunk, attrs["TEXCOORD_0"])
                    if uv.shape[0] != v_count:
                        errors.append(f"GLB {path}: TEXCOORD_0 count != POSITION count")
                    if not np.all(np.isfinite(uv)):
                        errors.append(f"GLB {path}: non-finite TEXCOORD_0 values")

                if "COLOR_0" in attrs:
                    col = _read_gltf_accessor(gltf, bin_chunk, attrs["COLOR_0"])
                    has_color = True
                    if col.shape[0] != v_count:
                        errors.append(f"GLB {path}: COLOR_0 count != POSITION count")
                    if not np.all(np.isfinite(col)):
                        errors.append(f"GLB {path}: non-finite COLOR_0 values")

                if "indices" in prim:
                    idx_arr = _read_gltf_accessor(gltf, bin_chunk, prim["indices"])
                    if idx_arr.size == 0 or idx_arr.size % 3 != 0:
                        errors.append(f"GLB {path}: index count {idx_arr.size} must be positive multiple of 3")
                    else:
                        if int(idx_arr.max()) >= v_count or int(idx_arr.min()) < 0:
                            errors.append(f"GLB {path}: triangle index out of range [0, {v_count - 1}]")
                        total_tris += idx_arr.size // 3
                else:
                    if v_count % 3 != 0:
                        errors.append(f"GLB {path}: non-indexed vertex count not multiple of 3")
                    total_tris += v_count // 3
            except Exception as exc:
                errors.append(f"GLB {path}: accessor read error: {exc}")

    stats.update(
        {
            "vertices": total_verts,
            "triangles": total_tris,
            "hasVertexColor": has_color,
            "bytes": len(data),
        }
    )
    return errors, warnings, stats


# ---------------------------------------------------------------------------
# Full .vfxbundle validator
# ---------------------------------------------------------------------------

def _safe_resolve_under(bundle_dir: Path, rel_path: str) -> Optional[Path]:
    candidate = (bundle_dir / rel_path).resolve()
    root = bundle_dir.resolve()
    try:
        candidate.relative_to(root)
    except ValueError:
        return None
    return candidate


def find_default_schema() -> Path:
    repo_root = Path(__file__).resolve().parent.parent.parent
    return repo_root / DEFAULT_SCHEMA_REL


def validate_bundle(
    bundle_dir: Path,
    schema_path: Optional[Path] = None,
) -> ValidationReport:
    bundle_dir = Path(bundle_dir).resolve()
    report = ValidationReport(bundle_dir=str(bundle_dir))

    if not bundle_dir.is_dir():
        report.add_error(f"Bundle directory does not exist: {bundle_dir}")
        return report

    spec_path = bundle_dir / "vfx_spec.v1.json"
    if not spec_path.is_file():
        report.add_error(f"Missing required manifest: {spec_path}")
        return report

    schema_file = Path(schema_path).resolve() if schema_path else find_default_schema()
    if not schema_file.is_file():
        report.add_error(f"Schema file not found: {schema_file}")
        return report

    try:
        schema = json.loads(schema_file.read_text(encoding="utf-8"))
    except Exception as exc:
        report.add_error(f"Failed to parse schema JSON {schema_file}: {exc}")
        return report

    try:
        spec = json.loads(spec_path.read_text(encoding="utf-8"))
    except Exception as exc:
        report.add_error(f"Failed to parse vfx_spec.v1.json: {exc}")
        return report

    # 1. JSON Schema validation
    for err in validate_against_schema(spec, schema):
        report.add_error(f"[schema] {err}")

    if not isinstance(spec, dict):
        return report

    # 2. Registry & semantic validation
    if spec.get("schemaVersion") != SCHEMA_VERSION_EXPECTED:
        report.add_error(
            f"[semantic] schemaVersion={spec.get('schemaVersion')!r}, expected {SCHEMA_VERSION_EXPECTED!r}"
        )

    style_profile = spec.get("styleProfile")
    supported_styles = spec.get("supportedStyles", [])
    if style_profile not in STYLE_PROFILES:
        report.add_error(f"[registry] Unknown styleProfile {style_profile!r}; allowed: {STYLE_PROFILES}")
    if isinstance(supported_styles, list):
        for s in supported_styles:
            if s not in STYLE_PROFILES:
                report.add_error(f"[registry] Unknown style in supportedStyles: {s!r}")
        if style_profile in STYLE_PROFILES and style_profile not in supported_styles:
            report.add_error(
                f"[semantic] styleProfile {style_profile!r} must be included in supportedStyles {supported_styles}"
            )

    timing = spec.get("timing", {})
    if isinstance(timing, dict):
        dur = timing.get("duration")
        peak = timing.get("peakTime")
        if _is_number(dur) and _is_number(peak) and peak > dur:
            report.add_error(f"[semantic] timing.peakTime ({peak}) exceeds timing.duration ({dur})")

    # 3. Assets validation (uniqueness, existence, deep format checks)
    assets = spec.get("assets", {})
    mesh_ids: Dict[str, Dict[str, Any]] = {}
    tex_ids: Dict[str, Dict[str, Any]] = {}

    for m in assets.get("meshes", []) if isinstance(assets, dict) else []:
        if not isinstance(m, dict):
            continue
        mid = m.get("id", "")
        if mid in mesh_ids:
            report.add_error(f"[assets] Duplicate mesh id '{mid}'")
        mesh_ids[mid] = m

        rel = m.get("path", "")
        fmt = m.get("format", "")
        if fmt and not rel.lower().endswith(f".{fmt}"):
            report.add_error(f"[assets] Mesh '{mid}' format '{fmt}' mismatches path '{rel}'")

        resolved = _safe_resolve_under(bundle_dir, rel)
        if resolved is None:
            report.add_error(f"[assets] Mesh '{mid}' path escapes bundle directory: '{rel}'")
            continue

        if fmt == "obj":
            errs, warns, st = validate_obj_file(resolved)
        elif fmt == "glb":
            errs, warns, st = validate_glb_file(resolved)
        else:
            errs, warns, st = [f"Unsupported mesh format '{fmt}' for '{mid}'"], [], {}

        for e in errs:
            report.add_error(f"[mesh:{mid}] {e}")
        for w in warns:
            report.add_warning(f"[mesh:{mid}] {w}")
        report.mesh_stats[mid] = st

    for t in assets.get("textures", []) if isinstance(assets, dict) else []:
        if not isinstance(t, dict):
            continue
        tid = t.get("id", "")
        if tid in tex_ids:
            report.add_error(f"[assets] Duplicate texture id '{tid}'")
        tex_ids[tid] = t

        rel = t.get("path", "")
        resolved = _safe_resolve_under(bundle_dir, rel)
        if resolved is None:
            report.add_error(f"[assets] Texture '{tid}' path escapes bundle directory: '{rel}'")
            continue

        errs, warns, st = validate_png_file(resolved)
        for e in errs:
            report.add_error(f"[texture:{tid}] {e}")
        for w in warns:
            report.add_warning(f"[texture:{tid}] {w}")

        # Color-space best practice warnings
        role = t.get("role")
        cs = t.get("colorSpace")
        if role in ("dissolve", "distort", "noise", "flow") and cs == "sRGB":
            report.add_warning(
                f"[texture:{tid}] role='{role}' should normally use colorSpace='linear' instead of 'sRGB'"
            )
        if role == "lut" and t.get("wrap") != "clamp":
            report.add_warning(f"[texture:{tid}] LUT texture should use wrap='clamp'")
        report.texture_stats[tid] = st

    # 4. Materials validation
    mat_ids: Dict[str, Dict[str, Any]] = {}
    for mat in spec.get("materials", []) if isinstance(spec.get("materials"), list) else []:
        if not isinstance(mat, dict):
            continue
        mat_id = mat.get("id", "")
        if mat_id in mat_ids:
            report.add_error(f"[materials] Duplicate material id '{mat_id}'")
        mat_ids[mat_id] = mat

        contract = mat.get("shaderContract")
        if contract not in SHADER_CONTRACTS:
            report.add_error(
                f"[registry] Material '{mat_id}' uses unregistered shaderContract {contract!r}; allowed: {SHADER_CONTRACTS}"
            )

        tex_map = mat.get("textures", {})
        if isinstance(tex_map, dict):
            for slot, ref_tid in tex_map.items():
                if ref_tid not in tex_ids:
                    report.add_error(
                        f"[materials:{mat_id}] texture slot '{slot}' references missing texture id '{ref_tid}'"
                    )

    # 5. Layers validation
    layer_ids = set()
    dimension = spec.get("dimension")
    for layer in spec.get("layers", []) if isinstance(spec.get("layers"), list) else []:
        if not isinstance(layer, dict):
            continue
        lid = layer.get("id", "")
        if lid in layer_ids:
            report.add_error(f"[layers] Duplicate layer id '{lid}'")
        layer_ids.add(lid)

        role = layer.get("role")
        mesh_ref = layer.get("meshId")
        mat_ref = layer.get("materialId")

        if mesh_ref is not None and mesh_ref not in mesh_ids:
            report.add_error(f"[layers:{lid}] meshId '{mesh_ref}' not declared in assets.meshes")
        if mat_ref is not None and mat_ref not in mat_ids:
            report.add_error(f"[layers:{lid}] materialId '{mat_ref}' not declared in materials")

        if role in ("mesh_emitter", "static_mesh") and mesh_ref is None:
            report.add_error(f"[layers:{lid}] role '{role}' requires meshId")
        if role not in ("point_light",) and mat_ref is None:
            report.add_error(f"[layers:{lid}] role '{role}' requires materialId")
        if dimension == "2D" and role == "sprite_2d" and "canvas2d" not in layer:
            report.add_warning(f"[layers:{lid}] 2D sprite layer missing recommended 'canvas2d' block")

        # Validate curve keyframes t in [0, 1] and monotonic
        curves = layer.get("curves", {})
        if isinstance(curves, dict):
            for cname, kfs in curves.items():
                if not isinstance(kfs, list):
                    continue
                prev_t = -1.0
                for k_idx, kf in enumerate(kfs):
                    if not (isinstance(kf, list) and len(kf) == 2 and _is_number(kf[0]) and _is_number(kf[1])):
                        continue
                    t_val = float(kf[0])
                    if t_val < 0.0 or t_val > 1.0:
                        report.add_error(
                            f"[layers:{lid}.curves.{cname}[{k_idx}]] time {t_val} outside [0.0, 1.0]"
                        )
                    if t_val < prev_t:
                        report.add_error(
                            f"[layers:{lid}.curves.{cname}[{k_idx}]] time {t_val} not monotonic (prev {prev_t})"
                        )
                    prev_t = t_val

    return report


def main(argv: Optional[List[str]] = None) -> int:
    parser = argparse.ArgumentParser(
        description="Validate an OpenVFX v1.0 .vfxbundle directory against schema and asset rules."
    )
    parser.add_argument("bundle_dir", type=Path, help="Path to <effect>.vfxbundle directory")
    parser.add_argument(
        "--schema",
        type=Path,
        default=None,
        help="Optional custom path to vfx_spec.v1.schema.json",
    )
    parser.add_argument(
        "--json-out",
        type=Path,
        default=None,
        help="Optional output path for JSON validation report",
    )
    args = parser.parse_args(argv)

    report = validate_bundle(args.bundle_dir, schema_path=args.schema)

    if args.json_out:
        args.json_out.parent.mkdir(parents=True, exist_ok=True)
        args.json_out.write_text(
            json.dumps(report.to_dict(), indent=2, ensure_ascii=False) + "\n",
            encoding="utf-8",
        )

    status = "PASS" if report.passed else "FAIL"
    print(f"[OpenVFX Validator] {status} | {report.bundle_dir}")
    print(
        f"  Meshes: {len(report.mesh_stats)} | Textures: {len(report.texture_stats)} | "
        f"Errors: {len(report.errors)} | Warnings: {len(report.warnings)}"
    )
    for w in report.warnings:
        print(f"  [WARN] {w}")
    for e in report.errors:
        print(f"  [FAIL] {e}")

    return 0 if report.passed else 1


if __name__ == "__main__":
    raise SystemExit(main())
