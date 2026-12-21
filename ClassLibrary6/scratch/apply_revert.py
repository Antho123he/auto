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

# Standardize line endings for consistent replacement
content = content.replace("\r\n", "\n")

for s in steps_to_revert:
    chunks = step_chunks.get(s, [])
    for i, c in enumerate(chunks):
        rep = c['replacement'].replace("\r\n", "\n")
        tgt = c['target'].replace("\r\n", "\n")
        assert content.count(rep) == 1, f"Failed on step {s} chunk {i}"
        content = content.replace(rep, tgt, 1)

# Restore Windows CRLF
content = content.replace("\n", "\r\n")

with open(plugin_path, "w", encoding="utf-8") as f:
    f.write(content)

print(f"Plugin.cs successfully reverted to 6:40 PM snapshot (Step 3048). Total length: {len(content)} characters.")
