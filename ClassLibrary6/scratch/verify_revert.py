import json
import os

path = os.path.expandvars(r"%USERPROFILE%\.gemini\antigravity-ide\brain\3f501325-e8a5-44d9-aef2-5edfe9935caf\.system_generated\logs\transcript_full.jsonl")

steps_to_revert = [3370, 3364, 3329, 3320, 3285, 3190, 3152, 3146]

step_chunks = {}

with open(path, "r", encoding="utf-8") as f:
    for line in f:
        data = json.loads(line)
        idx = data.get('step_index', 0)
        if idx in steps_to_revert and data.get('type') == 'PLANNER_RESPONSE':
            for tc in data.get('tool_calls', []):
                args = tc.get('args', {})
                if tc.get('name') == 'replace_file_content':
                    step_chunks[idx] = [{
                        'target': args.get('TargetContent'),
                        'replacement': args.get('ReplacementContent')
                    }]
                elif tc.get('name') == 'multi_replace_file_content':
                    chunks = args.get('ReplacementChunks', [])
                    step_chunks[idx] = [{
                        'target': c.get('TargetContent'),
                        'replacement': c.get('ReplacementContent')
                    } for c in chunks]

print("Found edits for steps:", sorted(step_chunks.keys()))
for s in steps_to_revert:
    chunks = step_chunks.get(s, [])
    print(f"Step {s}: {len(chunks)} chunks")
