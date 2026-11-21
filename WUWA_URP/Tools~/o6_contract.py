#!/usr/bin/env python3
"""Check the native MRT6.w AO/FFT byte contract."""

from __future__ import annotations

import argparse
import json
import math
from pathlib import Path


def quantize_unit(value: float) -> int:
    value = max(0.0, min(1.0, float(value)))
    return int(math.floor(value * 255.0 + 0.5))


def pack(ao_byte: int, fft_nibble: int) -> int:
    if not 0 <= ao_byte <= 255:
        raise ValueError("ao_byte must be in [0, 255]")
    if not 0 <= fft_nibble <= 15:
        raise ValueError("fft_nibble must be in [0, 15]")
    return (ao_byte & 0xF0) | fft_nibble


def decode(encoded: float) -> tuple[int, int]:
    packed = quantize_unit(encoded)
    return packed & 0xF0, packed & 0x0F


def run() -> dict:
    cases = 0
    failures: list[dict[str, int]] = []
    for ao_byte in range(256):
        encoded_ao = ao_byte / 255.0
        for fft_nibble in range(16):
            encoded = pack(ao_byte, fft_nibble) / 255.0
            ao_bits, fft_bits = decode(encoded)
            cases += 1
            expected_ao = ao_byte & 0xF0
            if (ao_bits, fft_bits) != (expected_ao, fft_nibble):
                failures.append({
                    "aoByte": ao_byte,
                    "fftNibble": fft_nibble,
                    "decodedAoBits": ao_bits,
                    "decodedFftNibble": fft_bits,
                })
    return {
        "passed": not failures,
        "cases": cases,
        "packedFormula": "(aoByte & 0xf0) | (fftNibble & 0x0f)",
        "decodeFormula": "packed=round(clamp(o6.w)*255); aoBits=packed&0xf0; fftNibble=packed&0x0f",
        "aoWeightDomain": "aoBits / 255",
        "fftSemantic": "producer-dependent response nibble; not AO",
        "failures": failures,
    }


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--write", type=Path, help="write the JSON report to this path")
    args = parser.parse_args()
    report = run()
    payload = json.dumps(report, indent=2) + "\n"
    if args.write:
        args.write.parent.mkdir(parents=True, exist_ok=True)
        args.write.write_text(payload, encoding="utf-8")
    else:
        print(payload, end="")
    return 0 if report["passed"] else 1


if __name__ == "__main__":
    raise SystemExit(main())
