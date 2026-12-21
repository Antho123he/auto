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

with open(plugin_path, "r", encoding="utf-8") as f:
    content = f.read().replace("\r\n", "\n")

# Invert edits in reverse order
for idx, name, args in reversed(edits):
    target = args.get("TargetContent", "").replace("\r\n", "\n")
    replacement = args.get("ReplacementContent", "").replace("\r\n", "\n")
    count = content.count(replacement)
    print(f"Step {idx}: occurrences of replacement = {count}")
    if count == 1:
        content = content.replace(replacement, target, 1)
        print(f"  Reverted step {idx}!")
    else:
        print(f"  FAILED to match replacement for step {idx}")

with open(r"c:\Users\awilk\RiderProjects\ClassLibrary6\ClassLibrary6\scratch\reverted_after_386.cs", "w", encoding="utf-8") as f:
    f.write(content)
