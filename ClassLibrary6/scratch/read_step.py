import json
import os

path = os.path.expandvars(r"%USERPROFILE%\.gemini\antigravity-ide\brain\3f501325-e8a5-44d9-aef2-5edfe9935caf\.system_generated\logs\transcript_full.jsonl")
with open(path, "r", encoding="utf-8") as f:
    for line in f:
        if '"step_index":3190' in line:
            data = json.loads(line)
            for tc in data.get("tool_calls", []):
                chunks = tc.get("args", {}).get("ReplacementChunks", [])
                if len(chunks) > 1:
                    print("CHUNK 1 TARGET:")
                    print(chunks[1].get("TargetContent", ""))
                    print("="*40)
                    print("CHUNK 1 REPLACEMENT:")
                    print(chunks[1].get("ReplacementContent", ""))
