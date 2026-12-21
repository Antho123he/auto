import json
import os

path = os.path.expandvars(r"%USERPROFILE%\.gemini\antigravity-ide\brain\3f501325-e8a5-44d9-aef2-5edfe9935caf\.system_generated\logs\transcript_full.jsonl")
with open(path, "r", encoding="utf-8") as f:
    for line in f:
        for s in range(3030, 3050):
            if f'"step_index":{s},' in line:
                data = json.loads(line)
                t_calls = data.get('tool_calls', [])
                names = [tc.get('name') for tc in t_calls]
                print(s, data.get('type'), names)
