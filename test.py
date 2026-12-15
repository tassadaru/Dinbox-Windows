# Tests Dinbox Live inside build\Dinbox.exe (built-in VLC, so no VLC install needed) against a loopback
# server with fictional accounts. Needs Python 3 and FFmpeg. Run after .\build.ps1:  python test.py

import http.server,threading,subprocess,pathlib,sys
from urllib.parse import urlsplit,parse_qs
import json
import tempfile
tmp=tempfile.TemporaryDirectory()
folder=pathlib.Path(tmp.name)
subprocess.run(["ffmpeg","-loglevel","error","-f","lavfi","-i","testsrc2=size=640x360:rate=25","-t","6","-c:v","libx264","-preset","ultrafast","-movflags","+faststart",str(folder/"test.mp4")],check=True)
subprocess.run(["ffmpeg","-loglevel","error","-i",str(folder/"test.mp4"),"-c","copy","-f","mpegts",str(folder/"sample.ts")],check=True)
video=(folder/"test.mp4").read_bytes()
class Handler(http.server.BaseHTTPRequestHandler):
 def do_GET(self):
  req=urlsplit(self.path)
  params=parse_qs(req.query)
  if req.path=="/player_api.php":
   if params.get("username")==["invalid"]:data={"user_info":{"auth":0}}
   elif params.get("username")!=["demo"] or params.get("password")!=["abc+123"]:return self.send_error(403)
   elif "action" not in params:data={"user_info":{"auth":1,"status":"Active","allowed_output_formats":["ts"]}}
   elif params["action"]==["get_simple_data_table"]:data={"epg_listings":[{"title":"VGVzdCB0aXRsZQ==","start":"2025-01-01 08:00:00","end":"2025-01-01 08:30:00","has_archive":1},{"title":"No archive","start":"2025-01-01 08:30:00","end":"2025-01-01 09:00:00","has_archive":0}]}
   elif params["action"]==["get_live_categories"]:data=[{"category_id":"2","category_name":"News"}]
   elif params["action"]==["get_live_streams"]:data=[{"category_id":2,"stream_id":7,"name":"Video test"},{"category_id":"3","stream_id":"8","name":"Other"}]
   else:return self.send_error(400)
   body=json.dumps(data).encode()
   self.send_response(200)
   self.send_header("Content-Type","application/json")
   self.send_header("Content-Length",str(len(body)))
   self.end_headers()
   self.wfile.write(body)
   return
  if req.path=="/live/demo/abc%2B123/7.ts":
   body=(folder/"sample.ts").read_bytes()
   self.send_response(200)
   self.send_header("Content-Type","video/mp2t")
   self.send_header("Content-Length",str(len(body)))
   self.end_headers()
   self.wfile.write(body)
   return
  if req.path!="/video.mp4":
   if params.get("client_id")!=["42"]:return self.send_error(400)
   if req.path=="/login/" and params.get("password")==["test +&?"] and params.get("api_key")==["sample"] and params.get("abonement")==["123"]:
    data={"data":{"authkey":"mock-session"}}
   elif params.get("authkey")!=["mock-session"]:return self.send_error(403)
   elif req.path=="/channel/list/":
    data={"channels":[{"id":3,"name":"Hidden","is_hidden":1},{"id":7,"name":"Video test","is_hidden":0},{"id":8,"name":"Other"}]}
   elif req.path=="/channel/url/" and params.get("cid")==["7"]:
    data={"uri":base+"/video.mp4"}
   else:return self.send_error(404)
   body=json.dumps(data).encode()
   self.send_response(200)
   self.send_header("Content-Type","application/json")
   self.send_header("Content-Length",str(len(body)))
   self.end_headers()
   self.wfile.write(body)
   return
  if self.path!="/video.mp4":return self.send_error(404)
  self.send_response(200)
  self.send_header("Content-Type","video/mp4")
  self.send_header("Content-Length",str(len(video)))
  self.end_headers()
  self.wfile.write(video)
with http.server.ThreadingHTTPServer(("127.0.0.1",0),Handler) as server:
 threading.Thread(target=server.serve_forever,daemon=True).start()
 base="http://127.0.0.1:%d"%server.server_port
 for mode,url in [("--test",base+"/video.mp4"),("--test-provider",base),("--test-xtream",base)]:
  result=subprocess.run(["build/Dinbox.exe",mode,url],timeout=60)  # the first run also unpacks the built-in VLC
  if result.returncode:break
 server.shutdown()
 print("Player test exit",result.returncode)
 sys.exit(result.returncode)

