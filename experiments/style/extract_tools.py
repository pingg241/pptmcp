"""Extract pptmcp tool schemas (names, descriptions, parameters) from the C# source into Markdown.
Usage: python3 extract_tools.py SRC_DIR OUT.md"""
import re, sys, pathlib

src = pathlib.Path(sys.argv[1])
files = {p: p.read_text(encoding="utf-8-sig") for p in src.rglob("*.cs")}

def parse_expr(text, i):
    """Parse a C# string expression starting at i (literals, dotted identifiers, +). Returns (tokens, end)."""
    toks = []
    n = len(text)
    while i < n:
        c = text[i]
        if c.isspace():
            i += 1; continue
        if c == '+':
            i += 1; continue
        if c == '"' :
            j = i + 1; buf = []
            while text[j] != '"':
                if text[j] == '\\':
                    nxt = text[j+1]
                    buf.append({'n': '\n', 't': '\t', '"': '"', '\\': '\\'}.get(nxt, nxt)); j += 2
                else:
                    buf.append(text[j]); j += 1
            toks.append(('s', ''.join(buf))); i = j + 1; continue
        m = re.match(r'[A-Za-z_][\w.]*', text[i:])
        if m:
            toks.append(('id', m.group(0))); i += m.end(); continue
        break
    return toks, i

consts = {}
for p, t in files.items():
    for m in re.finditer(r'const string (\w+)\s*=', t):
        toks, _ = parse_expr(t, m.end())
        cls = re.findall(r'(?:class|struct)\s+(\w+)', t[:m.start()])
        consts[(cls[-1] if cls else '') + '.' + m.group(1)] = toks
        consts.setdefault(m.group(1), toks)

def resolve(toks, depth=0, cls=''):
    out = []
    for k, v in toks:
        if k == 's':
            out.append(v)
        else:
            key = (cls + '.' + v) if (cls + '.' + v) in consts else (v if v in consts else '.'.join(v.split('.')[-2:]))
            if key not in consts:
                key = v.split('.')[-1]
            out.append(resolve(consts[key], depth+1, key.split('.')[0] if '.' in key else cls) if key in consts and depth < 10 else '{' + v + '}')
    return ''.join(out)

def desc_at(t, pos, cls=''):
    toks, end = parse_expr(t, pos)
    return resolve(toks, 0, cls), end

lines = ["# pptmcp tools (extracted from source)\n"]
for p in sorted(files):
    if 'Tools' not in p.parts: continue
    t = files[p]
    for m in re.finditer(r'\[McpServerTool\(Name = "(\w+)"[^\]]*\]\s*\[Description\(', t):
        d, end = desc_at(t, m.end())
        # method signature until '=>' or '{' at depth 0 after ')'
        sig_start = t.find('(', t.find('public', end))
        depth = 0; k = sig_start
        while True:
            if t[k] == '(': depth += 1
            elif t[k] == ')':
                depth -= 1
                if depth == 0: break
            k += 1
        sig = t[sig_start+1:k]
        lines.append(f"## {m.group(1)}\n\n{d}\n")
        parts, depth, cur, q = [], 0, '', False
        for ch in sig:
            if ch == '"' : q = not q
            if not q:
                if ch in '([<': depth += 1
                elif ch in ')]>': depth -= 1
                elif ch == ',' and depth == 0:
                    parts.append(cur); cur = ''; continue
            cur += ch
        parts.append(cur)
        for part in parts:
            pd = ''
            dm = re.search(r'\[Description\(', part)
            if dm:
                pd, pe = desc_at(part, dm.end())
                rest = part[pe:].lstrip(') ]')
            else:
                rest = part.strip()
            decl = re.match(r'\s*([\w?<>\[\],. ]+?)\s+(\w+)(\s*=\s*.+)?\s*$', rest, re.S)
            if decl and 'CancellationToken' not in decl.group(1):
                lines.append(f"- `{decl.group(2)}` ({decl.group(1).strip()}): {pd}")
        lines.append("")

# nested spec types
spec = files[src / 'Builders' / 'Specs.cs']
for cm in re.finditer(r'public sealed class (\w+)\s*\{', spec):
    body_end = spec.find('\npublic sealed class', cm.end())
    body = spec[cm.end(): body_end if body_end > 0 else len(spec)]
    lines.append(f"## type {cm.group(1)}\n")
    prev = 0
    for pm in re.finditer(r'public (?:required )?([\w?<>\[\]]+) (\w+) \{ get; init; \}', body):
        chunk = body[prev:pm.start()]
        prev = pm.end()
        d = ''
        dm = chunk.rfind('[Description(')
        if dm >= 0:
            d, _ = desc_at(chunk, dm + len('[Description('), cm.group(1))
        lines.append(f"- `{pm.group(2)[0].lower() + pm.group(2)[1:]}` ({pm.group(1)}): {d}")
    lines.append("")
pathlib.Path(sys.argv[2]).write_text('\n'.join(lines), encoding='utf-8')
print(len(lines), "lines")
