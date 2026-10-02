"""사용설명서.md -> 사용설명서.pdf

실행:  python doc/사용설명서/build-pdf.py
필요:  Python `markdown` 패키지, Microsoft Edge(머리 없는 모드로 PDF 인쇄)

설명서 맨 위의 `버전:` 값이 kids_license.csproj의 <Version>과 다르면 멈춘다.
버전을 올리고 설명서를 안 고친 채 릴리스가 나가는 것을 막기 위해서다.
"""
import re
import subprocess
import sys
import tempfile
from pathlib import Path

import markdown

HERE = Path(__file__).resolve().parent
REPO = HERE.parent.parent
SRC = HERE / "사용설명서.md"
OUT = HERE / "사용설명서.pdf"
CSPROJ = REPO / "src" / "kids_license" / "kids_license" / "kids_license.csproj"
EDGE_CANDIDATES = [
    Path(r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"),
    Path(r"C:\Program Files\Microsoft\Edge\Application\msedge.exe"),
]

CSS = """
@page { size: A4; margin: 20mm 18mm 20mm 18mm; }
* { box-sizing: border-box; }
body { font-family: "Malgun Gothic", "맑은 고딕", sans-serif; font-size: 11pt;
       line-height: 1.7; color: #1b1b19; margin: 0; }
.cover { height: 250mm; display: flex; flex-direction: column; justify-content: center;
         page-break-after: always; }
.cover .label { font-size: 12pt; color: #8a6d00; letter-spacing: 0.08em; margin-bottom: 8mm; }
.cover h1 { font-size: 30pt; line-height: 1.3; margin: 0 0 14mm 0; border: 0; padding: 0; }
.cover .bar { width: 28mm; height: 3mm; background: #ffdb32; margin-bottom: 14mm; }
.cover table { width: auto; border: 0; font-size: 12pt; }
.cover td { border: 0; padding: 2mm 8mm 2mm 0; background: none; }
.cover td:first-child { color: #6c6c6c; }
.toc { page-break-after: always; }
.toc h2 { border: 0; }
.toc ul { list-style: none; padding-left: 0; }
.toc ul ul { padding-left: 7mm; font-size: 10pt; }
.toc li { margin: 2.5mm 0; }
.toc a { color: #1b1b19; text-decoration: none; }
h2 { font-size: 16pt; margin: 11mm 0 4mm 0; padding-bottom: 2mm;
     border-bottom: 0.6mm solid #ffdb32; page-break-after: avoid; }
h3 { font-size: 12.5pt; margin: 8mm 0 3mm 0; page-break-after: avoid; }
p { margin: 0 0 3.5mm 0; }
ul, ol { margin: 0 0 4mm 0; padding-left: 7mm; }
li { margin: 1.2mm 0; }
table { width: 100%; border-collapse: collapse; margin: 3mm 0 6mm 0; font-size: 10.5pt;
        page-break-inside: avoid; }
th, td { border: 0.3mm solid #d8d2c0; padding: 2.2mm 3mm; text-align: left; vertical-align: top; }
th { background: #fff5c6; font-weight: 700; white-space: nowrap; }
code { font-family: Consolas, "Malgun Gothic", monospace; font-size: 10pt;
       background: #f4f1e6; padding: 0.3mm 1.2mm; border-radius: 1mm; }
strong { font-weight: 700; }
"""


sys.stdout.reconfigure(encoding="utf-8")
sys.stderr.reconfigure(encoding="utf-8")


def fail(message: str) -> None:
    print(f"실패: {message}", file=sys.stderr)
    sys.exit(1)


def main() -> None:
    text = SRC.read_text(encoding="utf-8")

    title_match = re.match(r"# (.+)\n", text)
    if not title_match:
        fail("설명서 첫 줄이 '# 제목' 형식이 아닙니다.")
    title = title_match.group(1).strip()

    # 제목 바로 아래 '항목: 값' 줄들이 표지 정보다.
    head, _, body = text.partition("\n## ")
    meta = dict(re.findall(r"^(\S+): (.+)$", head, flags=re.M))
    body = "## " + body

    project_version = re.search(r"<Version>([^<]+)</Version>", CSPROJ.read_text(encoding="utf-8"))
    if not project_version:
        fail("csproj에서 <Version>을 찾지 못했습니다.")
    if meta.get("버전") != project_version.group(1).strip():
        fail(f"설명서 버전({meta.get('버전')})과 프로그램 버전({project_version.group(1)})이 다릅니다. "
             "설명서 내용을 새 버전에 맞게 고치고 '버전:' 줄도 바꾸세요.")

    md = markdown.Markdown(extensions=["tables", "toc"], extension_configs={"toc": {"toc_depth": "2-3"}})
    body_html = md.convert(body)

    meta_rows = "".join(f"<tr><td>{key}</td><td>{value}</td></tr>" for key, value in meta.items())
    html = f"""<!doctype html>
<html lang="ko"><head><meta charset="utf-8"><title>{title}</title><style>{CSS}</style></head>
<body>
<section class="cover">
  <div class="label">사용 설명서</div>
  <h1>{title.replace(' 사용 설명서', '')}</h1>
  <div class="bar"></div>
  <table>{meta_rows}</table>
</section>
<section class="toc"><h2>차례</h2>{md.toc}</section>
{body_html}
</body></html>"""

    edge = next((path for path in EDGE_CANDIDATES if path.exists()), None)
    if edge is None:
        fail("Microsoft Edge를 찾지 못했습니다.")

    with tempfile.TemporaryDirectory() as tmp:
        html_path = Path(tmp) / "manual.html"
        html_path.write_text(html, encoding="utf-8")
        subprocess.run(
            [str(edge), "--headless", "--disable-gpu", "--no-pdf-header-footer",
             f"--user-data-dir={Path(tmp) / 'edge-profile'}",
             f"--print-to-pdf={OUT}", html_path.as_uri()],
            check=True, capture_output=True, timeout=120,
        )

    if not OUT.exists() or OUT.stat().st_size == 0:
        fail("PDF가 만들어지지 않았습니다.")
    print(f"완료: {OUT} ({OUT.stat().st_size / 1024:.0f} KB)")


if __name__ == "__main__":
    main()
