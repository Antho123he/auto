import json
import os

path = os.path.expandvars(r"%USERPROFILE%\.gemini\antigravity-ide\brain\2bbb2533-44d1-45ce-9e6a-242c70a0e0e8\.system_generated\logs\transcript_full.jsonl")
plugin_path = r"c:\Users\awilk\RiderProjects\ClassLibrary6\ClassLibrary6\Plugin.cs"

edits = []
with open(path, "r", encoding="utf-8") as f:
    for line in f:
        data = json.loads(line)
        idx = data.get("step_index", 0)
        if idx > 386:
            for tc in data.get("tool_calls", []):
                name = tc.get("name")
                if name in ("replace_file_content", "multi_replace_file_content"):
                    args = tc.get("args", {})
                    tf = args.get("TargetFile", "").replace("/", "\\")
                    if "Plugin.cs" in tf:
                        edits.append((idx, name, args))

print(f"Edits after step 386: {len(edits)}")
for idx, name, _ in edits:
    print(f"  Step {idx}: {name}")
