import json
import os

path = os.path.expandvars(r"%USERPROFILE%\.gemini\antigravity-ide\brain\2bbb2533-44d1-45ce-9e6a-242c70a0e0e8\.system_generated\logs\transcript_full.jsonl")

with open(path, "r", encoding="utf-8") as f:
    for line in f:
        data = json.loads(line)
        idx = data.get('step_index', 0)
        t = data.get('type')
        if t == 'USER_INPUT':
            print(f"USER step {idx}: {data.get('content', '')[:100]}...")
        elif t == 'PLANNER_RESPONSE':
            for tc in data.get('tool_calls', []):
                name = tc.get('name')
                if name in ['write_to_file', 'replace_file_content', 'multi_replace_file_content']:
                    target = tc.get('args', {}).get('TargetFile', '')
                    print(f"  STEP {idx}: {name} on {target}")
