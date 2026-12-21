import json
import os

path = os.path.expandvars(r"%USERPROFILE%\.gemini\antigravity-ide\brain\3f501325-e8a5-44d9-aef2-5edfe9935caf\.system_generated\logs\transcript_full.jsonl")
plugin_path = r"c:\Users\awilk\RiderProjects\ClassLibrary6\ClassLibrary6\Plugin.cs"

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

with open(plugin_path, "r", encoding="utf-8") as f:
    content = f.read()

# Make sure line endings are standardized for comparison
content = content.replace("\r\n", "\n")

all_matched = True

for s in steps_to_revert:
    chunks = step_chunks.get(s, [])
    print(f"\n--- Testing Revert of Step {s} ({len(chunks)} chunks) ---")
    for i, c in enumerate(chunks):
        rep = c['replacement'].replace("\r\n", "\n")
        tgt = c['target'].replace("\r\n", "\n")
        count = content.count(rep)
        if count == 1:
            content = content.replace(rep, tgt, 1)
            print(f"  Chunk {i}: OK (replaced 1 instance)")
        else:
            print(f"  Chunk {i}: MISMATCH! Found {count} instances.")
            print(f"  Looking for:\n{rep[:120]}...\n")
            all_matched = False

print(f"\nResult: {'SUCCESS! All chunks reverted cleanly.' if all_matched else 'FAILED some chunks.'}")
