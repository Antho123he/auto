import json
import os

path = os.path.expandvars(r"%USERPROFILE%\.gemini\antigravity-ide\brain\2bbb2533-44d1-45ce-9e6a-242c70a0e0e8\.system_generated\logs\transcript_full.jsonl")

with open(path, "r", encoding="utf-8") as f:
    for line in f:
        data = json.loads(line)
        idx = data.get('step_index', 0)
        if 341 <= idx <= 387:
            t = data.get('type')
            tc = data.get('tool_calls', [])
            if tc:
                for call in tc:
                    print(f"STEP {idx}: {call.get('name')} {call.get('args', {}).get('TargetFile', '')}")
            elif data.get('content'):
                print(f"STEP {idx} ({t}): {data.get('content')[:150]}")
