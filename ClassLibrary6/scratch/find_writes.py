import json

transcript_path = r"C:\Users\awilk\.gemini\antigravity-ide\brain\662dce36-7ebe-458c-aea8-416dc85c69d2\.system_generated\logs\transcript_full.jsonl"

full_writes = []
with open(transcript_path, "r", encoding="utf-8") as f:
    for i, line in enumerate(f):
        d = json.loads(line)
        for t in d.get("tool_calls", []):
            if t.get("name") == "write_to_file":
                args = t.get("args", {})
                if "plugin.cs" in args.get("TargetFile", ""):
                    full_writes.append((i, d.get("step_index"), len(args.get("CodeContent", ""))))

print("Full writes to plugin.cs:", full_writes)
