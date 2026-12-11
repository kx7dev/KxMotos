#!/bin/bash
# Refaz o modelo a partir da cópia do .blend: refazer.sh <copia.blend> <saida> <projeto Unity (QA)>
D="$(cygpath -w "$(cd "$(dirname "$0")" && pwd)")"; BL="/c/Program Files/Blender Foundation/Blender 5.3/blender.exe"
"$BL" -b "$1" -P "$D\\preparar.py" -- "$2" > "$2/preparar.log" 2>&1; grep -E "triâng|boca|Error|Traceback|line " "$2/preparar.log" | cut -c1-400
cp "$2/CG160_KxMotos.blend" "$2/medidas.json" "$(dirname "$0")/../../ArtSources/CG160/"
mkdir -p "$3/Assets/KxMotos/Resources/MotoCG160" && cp "$2/Honda_CG160_Fan_2025.fbx" "$3/Assets/KxMotos/Resources/MotoCG160/"
