import json
import os

path = os.path.expandvars(r"%USERPROFILE%\.gemini\antigravity-ide\brain\2bbb2533-44d1-45ce-9e6a-242c70a0e0e8\.system_generated\logs\transcript_full.jsonl")

with open(path, "r", encoding="utf-8") as f:
    for line in f:
        data = json.loads(line)
        idx = data.get('step_index', 0)
        if idx in [374, 376, 378, 380]:
            print(f"=== STEP {idx} ===")
            for tc in data.get('tool_calls', []):
                print(tc.get('args', {}).get('CommandLine'))
