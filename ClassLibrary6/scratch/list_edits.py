import json
import os

path = os.path.expandvars(r"%USERPROFILE%\.gemini\antigravity-ide\brain\3f501325-e8a5-44d9-aef2-5edfe9935caf\.system_generated\logs\transcript_full.jsonl")
with open(path, "r", encoding="utf-8") as f:
    for line in f:
        data = json.loads(line)
        idx = data.get('step_index', 0)
        if idx >= 3045:
            if data.get('type') == 'PLANNER_RESPONSE':
                for tc in data.get('tool_calls', []):
                    if tc.get('name') in ['replace_file_content', 'multi_replace_file_content', 'write_to_file']:
                        print(f"Step {idx}: {tc.get('name')}")
