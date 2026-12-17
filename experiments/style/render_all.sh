#!/bin/bash
# Render every plan in PLANS_DIR to .pptx, PDF, per-slide PNG and one contact sheet per deck.
# Usage: ./render_all.sh PLANS_DIR OUT_DIR   (needs python-pptx, lxml, LibreOffice, poppler-utils, ImageMagick)
set -e
plans=$1; out=$2; here=$(cd "$(dirname "$0")" && pwd)
mkdir -p "$out"
for f in "$plans"/*.json; do
  b=$(basename "$f" .json); flag=""
  [[ $b == A_* ]] && flag="--old-shadow"   # condition A ran with the old tools: shadow:true was a hard shadow
  [[ $b == [AB]_* ]] && flag="$flag --default-outline"   # A and B ran before shapes lost the default theme outline
  python3 "$here/render.py" "$f" "$out/$b.pptx" $flag | grep -v Decorative || true
done
(cd "$out" && timeout 600 soffice --headless --convert-to pdf ./*.pptx >/dev/null 2>&1)
for p in "$out"/*.pdf; do
  b=$(basename "$p" .pdf); rm -rf "$out/png/$b"; mkdir -p "$out/png/$b"
  pdftoppm -r 50 -png "$p" "$out/png/$b/s"
  montage "$out/png/$b"/s-*.png -tile 4x -geometry +6+6 -background '#9aa0a6' "$out/sheet_$b.png"
done
