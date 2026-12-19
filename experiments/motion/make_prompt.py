import json, sys, re, pathlib
cond, brief_key = sys.argv[1], sys.argv[2]
# EXP_DIR holds briefs.json, <cond>/skills, <cond>/tools.md and runs/; PROMPT picks the template
import os
base = pathlib.Path(os.environ.get('EXP_DIR', '.'))
here = pathlib.Path(__file__).parent
briefs = json.load(open(base/'briefs.json'))
skills = []
for d in sorted((base/cond/'skills').iterdir()):
    head = (d/'SKILL.md').read_text(encoding='utf-8').split('---')[1]
    name = re.search(r'name:\s*(.+)', head).group(1).strip()
    desc = re.search(r'description:\s*(.+)', head).group(1).strip()
    skills.append(f"  - {name}（目录 {d}）：{desc}")
t = (here/os.environ.get('PROMPT', 'prompt2.txt')).read_text(encoding='utf-8')
print(t.replace('{out}', str(base/'runs'/f'{cond}_{brief_key}.json')).replace('{tools}', str(base/cond/'tools.md'))
      .replace('{skills}', '\n'.join(skills)).replace('{brief}', briefs[brief_key]))
