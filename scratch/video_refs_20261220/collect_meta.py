"""Collect yt-dlp metadata + ffprobe stream facts for the 7 reference videos."""
import json, glob, os, subprocess, sys

HERE = os.path.dirname(os.path.abspath(__file__))
MP4 = os.path.join(HERE, "mp4")
ORDER = ["oYcsJgq0ar8", "rUr_Wtvy1kg", "LkKM5L5-T6o", "iF41bL-NMlo",
         "TptiMPMvB_w", "j5ahC7lGoig", "ToThSARSW9U"]


def probe(path):
    out = subprocess.run(
        ["ffprobe", "-v", "error", "-select_streams", "v:0",
         "-show_entries", "stream=width,height,r_frame_rate,nb_frames,duration,codec_name",
         "-show_entries", "format=duration,size",
         "-of", "json", path],
        capture_output=True, text=True)
    if out.returncode != 0:
        return {"error": out.stderr.strip()[:300]}
    j = json.loads(out.stdout)
    s = (j.get("streams") or [{}])[0]
    f = j.get("format", {})
    fr = s.get("r_frame_rate", "0/1")
    try:
        num, den = fr.split("/")
        fps = float(num) / float(den) if float(den) else 0.0
    except Exception:
        fps = 0.0
    return {
        "width": s.get("width"), "height": s.get("height"),
        "fps": round(fps, 3), "codec": s.get("codec_name"),
        "duration_s": round(float(f.get("duration") or s.get("duration") or 0), 3),
        "size_mb": round(int(f.get("size", 0)) / 1e6, 2),
    }


rows = []
for vid in ORDER:
    row = {"id": vid, "url": f"https://www.youtube.com/watch?v={vid}"}
    ij = os.path.join(MP4, vid + ".info.json")
    if os.path.exists(ij):
        with open(ij, "r", encoding="utf-8") as fh:
            info = json.load(fh)
        row.update({
            "title": info.get("title"),
            "uploader": info.get("uploader") or info.get("channel"),
            "duration_s_meta": info.get("duration"),
            "upload_date": info.get("upload_date"),
            "view_count": info.get("view_count"),
            "like_count": info.get("like_count"),
            "comment_count": info.get("comment_count"),
            "resolution_meta": f"{info.get('width')}x{info.get('height')}",
            "fps_meta": info.get("fps"),
            "description_head": (info.get("description") or "")[:400],
        })
    mp4 = os.path.join(MP4, vid + ".mp4")
    if os.path.exists(mp4):
        row["file"] = os.path.basename(mp4)
        row["probe"] = probe(mp4)
        row["download_ok"] = True
    else:
        row["download_ok"] = False
        part = glob.glob(os.path.join(MP4, vid + "*.part"))
        if part:
            row["partial"] = os.path.basename(part[0])
            row["partial_bytes"] = os.path.getsize(part[0])
    rows.append(row)

with open(os.path.join(HERE, "video_meta.json"), "w", encoding="utf-8") as fh:
    json.dump(rows, fh, indent=2)

for r in rows:
    p = r.get("probe", {})
    print(f"{r['id']:14s} ok={r['download_ok']!s:5s} {str(r.get('title'))[:44]:46s} "
          f"{p.get('width')}x{p.get('height')} {p.get('fps')}fps {p.get('duration_s')}s "
          f"views={r.get('view_count')} up={r.get('upload_date')}")
