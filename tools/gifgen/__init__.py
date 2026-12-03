"""High-quality dark-background VFX GIF and contact-sheet compositor."""

from .palette_engine import (
    PaletteConfig,
    QuantizationMetrics,
    build_global_vfx_palette,
    encode_vfx_gif,
    evaluate_gif_quality,
    quantize_frames,
)

__all__ = [
    "PaletteConfig",
    "QuantizationMetrics",
    "build_global_vfx_palette",
    "encode_vfx_gif",
    "evaluate_gif_quality",
    "quantize_frames",
]
