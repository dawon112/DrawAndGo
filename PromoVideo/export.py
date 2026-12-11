#!/usr/bin/env python3
"""Follow My Line 홍보영상 빌드 도구 (Python 표준 라이브러리 + ffmpeg + Chrome/Edge 만 사용)

  python PromoVideo/export.py serve                 미리보기 서버 (http://127.0.0.1:8765/PromoVideo/index.html)
  python PromoVideo/export.py render                최종 영상 → PromoVideo/out/FollowMyLine_Promo.mp4
  python PromoVideo/export.py render --from 16 --to 26   일부 구간만 (확인용)
"""
import argparse
import http.server
import json
import os
import re
import shutil
import subprocess
import sys
import tempfile
import threading
import time
import urllib.parse
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
PV = ROOT / 'PromoVideo'
CLIPS = PV / 'clips'
SFX = PV / 'sfx'
OUT = PV / 'out'
CACHE = Path(os.environ.get('FML_CACHE', PV / '_cache'))
FPS, W, H, DURATION = 30, 1920, 1080, 47.4  # promo.js 의 DURATION 과 같게
CHUNK = 6.0             # 브라우저 하나가 그리는 길이(초)
CLIP_MAX = 12.0          # 슬롯 하나에서 뽑아 두는 최대 길이(초)
FFMPEG = shutil.which('ffmpeg') or 'ffmpeg'
FFPROBE = shutil.which('ffprobe') or 'ffprobe'
VIDEO_EXT = ('.mp4', '.mov', '.mkv', '.webm', '.avi')


def run(cmd, **kw):
    r = subprocess.run(cmd, capture_output=True, text=True, encoding='utf-8', errors='replace', **kw)
    if r.returncode != 0:
        raise RuntimeError(f'명령 실패: {" ".join(map(str, cmd))}\n{r.stderr[-2000:]}')
    return r


# ───────────── 효과음 합성 (프로젝트에 없는 소리만) ─────────────
SFX_DEF = {
    'pop':    ('0.55*sin(2*PI*(520*t+2600*t*t))*exp(-26*t)', 0.16, ''),
    'chime':  ('0.28*sin(2*PI*1318.5*t)*exp(-5*t)+0.26*gte(t,0.08)*sin(2*PI*1760*(t-0.08))*exp(-5*(t-0.08))'
               '+0.24*gte(t,0.16)*sin(2*PI*2637*(t-0.16))*exp(-4*(t-0.16))+0.08*sin(2*PI*5274*t)*exp(-9*t)', 1.1, ''),
    'slap':   ('(random(0)*2-1)*exp(-38*t)*0.9+0.5*sin(2*PI*110*t)*exp(-30*t)', 0.2, ',lowpass=f=1800'),
    'swoosh': ('(random(0)*2-1)*sin(PI*t/0.42)*0.55', 0.42, ',bandpass=f=1400:w=1100'),
    'jump':   ('0.45*sin(2*PI*(300*t+1500*t*t))*exp(-9*t)', 0.28, ''),
    'click':  ('(random(0)*2-1)*exp(-120*t)*0.8+gte(t,0.07)*(random(0)*2-1)*exp(-110*(t-0.07))*0.6', 0.18, ',highpass=f=900'),
}


def prepare_sfx():
    SFX.mkdir(parents=True, exist_ok=True)
    for name, (expr, dur, extra) in SFX_DEF.items():
        f = SFX / f'{name}.wav'
        if f.exists():
            continue
        run([FFMPEG, '-y', '-loglevel', 'error', '-f', 'lavfi', '-i', f"aevalsrc='{expr}':s=48000:d={dur}",
             '-af', f'afade=t=out:st={dur - 0.03}:d=0.03{extra}', '-ac', '2', str(f)])


# ───────────── 녹화 클립 → JPG 프레임 ─────────────
def load_config():
    cfg = json.loads((CLIPS / 'clips.json').read_text(encoding='utf-8'))
    return {k: v for k, v in cfg.items() if not k.startswith('_')}


def clip_source(slot, ent):
    if ent.get('file'):
        p = Path(ent['file'])
        p = p if p.is_absolute() else CLIPS / p
        return p if p.exists() else None
    for ext in VIDEO_EXT:
        p = CLIPS / f'{slot}{ext}'
        if p.exists():
            return p
    return None


def has_audio(path):
    """소리 트랙이 있고, 실제로 들리는 소리가 있을 때만 True (무음 트랙은 없는 것으로 봐요)."""
    r = subprocess.run([FFPROBE, '-v', 'error', '-select_streams', 'a', '-show_entries', 'stream=index', '-of', 'csv=p=0', str(path)],
                       capture_output=True, text=True)
    if not r.stdout.strip():
        return False
    r = subprocess.run([FFMPEG, '-hide_banner', '-i', str(path), '-vn', '-af', 'volumedetect', '-f', 'null', '-'],
                       capture_output=True, text=True, encoding='utf-8', errors='replace')
    m = re.search(r'max_volume:\s*(-?[\d.]+|-inf) dB', r.stderr)
    return bool(m) and m.group(1) != '-inf' and float(m.group(1)) > -50


def prepare_clips():
    resolved = {}
    frames_root = CACHE / 'frames'
    for slot, ent in load_config().items():
        src = clip_source(slot, ent)
        if not src:
            continue
        d = frames_root / slot
        stamp = f'{src}|{src.stat().st_mtime}|{ent.get("in", 0)}'
        stamp_file = d / '_stamp.txt'
        if not (stamp_file.exists() and stamp_file.read_text(encoding='utf-8') == stamp):
            print(f'  클립 준비: {slot} ← {src.name}')
            shutil.rmtree(d, ignore_errors=True)
            d.mkdir(parents=True)
            run([FFMPEG, '-y', '-loglevel', 'error', '-ss', str(ent.get('in', 0)), '-i', str(src), '-t', str(CLIP_MAX),
                 '-vf', 'fps=30,scale=1280:-2:flags=lanczos', '-q:v', '3', str(d / '%04d.jpg')])
            stamp_file.write_text(stamp, encoding='utf-8')
        n = len(list(d.glob('*.jpg')))
        if n:
            resolved[slot] = {'frames': n, 'dir': f'/_cache/frames/{slot}/', 'src': str(src),
                              'in': float(ent.get('in', 0)), 'volume': float(ent.get('volume', 0.8)), 'audio': has_audio(src),
                              'speed': min(2.0, max(0.5, float(ent.get('speed', 1) or 1)))}
    CACHE.mkdir(parents=True, exist_ok=True)
    (CACHE / 'resolved.json').write_text(json.dumps(resolved, ensure_ascii=False, indent=1), encoding='utf-8')
    return resolved


# ───────────── HTTP 서버 ─────────────
class State:
    ff = None
    frames = 0
    audio = None
    done = threading.Event()
    error = None
    next = None
    lock = threading.Lock()


class Handler(http.server.SimpleHTTPRequestHandler):
    protocol_version = 'HTTP/1.1'

    def __init__(self, *a, **kw):
        super().__init__(*a, directory=str(ROOT), **kw)

    def translate_path(self, path):
        p = urllib.parse.unquote(urllib.parse.urlsplit(path).path)
        if p.startswith('/_cache/'):
            return str(CACHE / p[len('/_cache/'):])
        return super().translate_path(path)

    def end_headers(self):
        self.send_header('Cache-Control', 'no-store')
        super().end_headers()

    def log_message(self, *a):
        pass

    def do_POST(self):
        try:
            self._post()
        except Exception as e:
            import traceback
            print('\n[server] POST 처리 오류:', e)
            traceback.print_exc()
            raise

    def _post(self):
        n = int(self.headers.get('Content-Length', 0))
        body = self.rfile.read(n)
        path = urllib.parse.urlsplit(self.path).path
        if path == '/__frame':
            # 재전송된 프레임이 두 번 쓰이지 않도록 순서 번호로 확인한다
            i = int(urllib.parse.parse_qs(urllib.parse.urlsplit(self.path).query)['i'][0])
            with State.lock:
                if State.next is None:
                    State.next = i
                if i == State.next:
                    if State.ff:
                        State.ff.stdin.write(body)
                    State.next += 1
                    State.frames += 1
                    if State.frames % 30 == 0:
                        print(f'\r  렌더링 {State.frames / FPS:5.1f}초', end='', flush=True)
        elif path == '/__audio':
            State.audio = json.loads(body.decode('utf-8'))
        elif path == '/__log':
            msg = body.decode('utf-8', 'replace')
            print('\n[page] ' + msg)
            if msg.startswith('ERROR'):
                State.error = msg
                State.done.set()
        elif path == '/__snap':   # 미리보기 확인용 정지 화면 저장
            name = urllib.parse.parse_qs(urllib.parse.urlsplit(self.path).query).get('name', ['snap'])[0]
            (CACHE / 'snaps').mkdir(parents=True, exist_ok=True)
            (CACHE / 'snaps' / f'{Path(name).name}.png').write_bytes(body)
        elif path == '/__done':
            State.done.set()
        self.send_response(200)
        self.send_header('Content-Length', '2')
        self.end_headers()
        self.wfile.write(b'ok')


class Server(http.server.ThreadingHTTPServer):
    allow_reuse_address = False   # Windows 에서는 True 면 같은 포트를 두 프로그램이 잡을 수 있다
    daemon_threads = True

    def handle_error(self, request, client_address):
        if isinstance(sys.exc_info()[1], (ConnectionError, BrokenPipeError)):
            return   # 브라우저를 닫을 때 끊기는 연결은 무시
        super().handle_error(request, client_address)


def start_server(port):
    srv = Server(('127.0.0.1', port), Handler)
    threading.Thread(target=srv.serve_forever, daemon=True).start()
    return srv


def find_browser():
    cands = [
        r'C:\Program Files\Google\Chrome\Application\chrome.exe',
        r'C:\Program Files (x86)\Google\Chrome\Application\chrome.exe',
        r'C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe',
        r'C:\Program Files\Microsoft\Edge\Application\msedge.exe',
    ]
    for c in cands:
        if Path(c).exists():
            return c
    for n in ('google-chrome', 'chromium', 'chrome', 'msedge'):
        if shutil.which(n):
            return shutil.which(n)
    sys.exit('Chrome 또는 Edge 를 찾을 수 없습니다.')


# ───────────── 오디오 믹스 ─────────────
def mix_audio(plan, resolved, t_from, t_to, out_wav):
    total = t_to - t_from
    inputs, filters, labels = [], [], []

    def add(path, t0, t1, src_in, vol, fade_in=0.0, fade_out=0.0, speed=1.0):
        s, e = max(t0, t_from), min(t1, t_to)
        if e - s <= 0.01:
            return
        k = len(labels)
        inputs.extend(['-ss', f'{src_in + (s - t0) * speed:.3f}', '-t', f'{(e - s) * speed:.3f}', '-i', str(path)])
        dur = e - s
        f = f'[{k}:a]aformat=sample_rates=48000:channel_layouts=stereo,volume={vol}'
        if speed != 1:
            f += f',atempo={speed}'
        if fade_in > 0 and s == t0:
            f += f',afade=t=in:st=0:d={fade_in}'
        if fade_out > 0 and e == t1:
            f += f',afade=t=out:st={max(0, dur - fade_out):.3f}:d={fade_out}'
        delay = int(round((s - t_from) * 1000))
        f += f',adelay={delay}:all=1[a{k}]'
        filters.append(f)
        labels.append(f'[a{k}]')

    def resolve(src):
        return (PV / urllib.parse.unquote(src)).resolve()

    for b in plan['bgm']:
        add(resolve(b['src']), b['t0'], b['t1'], b.get('in', 0), b['vol'], b.get('fadeIn', 0), b.get('fadeOut', 0))
    for s in plan['sfx']:
        p = resolve(s['src'])
        dur = float(run([FFPROBE, '-v', 'error', '-show_entries', 'format=duration', '-of', 'csv=p=0', str(p)]).stdout.strip())
        add(p, s['t'], s['t'] + dur, 0, s['vol'])
    for c in plan['clips']:
        r = resolved.get(c['slot'])
        if r and r['audio'] and r['volume'] > 0:
            add(r['src'], c['t0'], c['t1'], r['in'], r['volume'], 0.05, 0.12, r.get('speed', 1))
    if not labels:
        run([FFMPEG, '-y', '-loglevel', 'error', '-f', 'lavfi', '-i', f'anullsrc=r=48000:cl=stereo', '-t', str(total), str(out_wav)])
        return
    graph = ';'.join(filters) + ';' + ''.join(labels) + \
        f'amix=inputs={len(labels)}:normalize=0:dropout_transition=0,loudnorm=I=-16:TP=-1.5:LRA=11,aresample=48000,apad,atrim=0:{total:.3f}[out]'
    script = CACHE / 'audio_graph.txt'
    script.write_text(graph, encoding='utf-8')
    run([FFMPEG, '-y', '-loglevel', 'error', *inputs, '-/filter_complex', str(script), '-map', '[out]', str(out_wav)])


# ───────────── 명령 ─────────────
def cmd_serve(args):
    prepare_sfx()
    res = prepare_clips()
    start_server(args.port)
    print(f'녹화 클립 {len(res)}개 사용 중: {", ".join(res) or "없음 (모두 임시 화면)"}')
    print(f'미리보기: http://127.0.0.1:{args.port}/PromoVideo/index.html   (끝내려면 Ctrl+C)')
    print(f'캐시 폴더: {CACHE}')
    try:
        while True:
            time.sleep(3600)
    except KeyboardInterrupt:
        pass


def cmd_render(args):
    t_from, t_to = args.from_, min(args.to, DURATION)
    prepare_sfx()
    resolved = prepare_clips()
    print(f'녹화 클립 {len(resolved)}개 사용: {", ".join(resolved) or "없음 (모두 임시 화면)"}')
    OUT.mkdir(parents=True, exist_ok=True)
    CACHE.mkdir(parents=True, exist_ok=True)
    video = CACHE / '_video.mp4'
    State.ff = subprocess.Popen([FFMPEG, '-y', '-loglevel', 'error', '-f', 'rawvideo', '-pix_fmt', 'rgba', '-s', f'{W}x{H}',
                                 '-r', str(FPS), '-i', '-', '-c:v', 'libx264', '-preset', 'medium', '-crf', '16',
                                 '-pix_fmt', 'yuv420p', '-movflags', '+faststart', str(video)], stdin=subprocess.PIPE)
    srv = start_server(args.port)
    t_start = time.time()
    # 브라우저 한 번에 오래 돌리면 점점 느려져서, 6초씩 나눠 새 브라우저로 그린다 (ffmpeg 는 하나로 이어 받음)
    chunks, t = [], t_from
    while t < t_to - 1e-6:
        chunks.append((t, min(t + CHUNK, t_to)))
        t += CHUNK
    try:
        for a, b in chunks:
            State.done.clear()
            frames_before, c_start = State.frames, time.time()
            url = f'http://127.0.0.1:{srv.server_address[1]}/PromoVideo/index.html?export=1&from={a:g}&to={b:g}'
            profile = tempfile.mkdtemp(prefix='fml_chrome_')
            browser = subprocess.Popen([find_browser(), '--headless=new', '--mute-audio', '--hide-scrollbars',
                                        '--no-first-run', '--no-default-browser-check', '--disable-extensions',
                                        '--disable-background-timer-throttling', '--disable-renderer-backgrounding',
                                        f'--user-data-dir={profile}', '--window-size=1920,1200', url],
                                       stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
            try:
                while not State.done.wait(1):
                    if browser.poll() is not None:
                        State.error = '브라우저가 예기치 않게 종료되었습니다.'
                        break
                    if time.time() - c_start > 60 and State.frames == frames_before:
                        State.error = '60초 동안 프레임이 오지 않았습니다. (페이지 오류 가능)'
                        break
            finally:
                browser.kill()
                browser.wait()
                shutil.rmtree(profile, ignore_errors=True)
            if State.error:
                break
    finally:
        State.ff.stdin.close()
        State.ff.wait()
        srv.shutdown()
    print()
    if State.error:
        sys.exit('실패: ' + State.error)
    print(f'  프레임 {State.frames}개, {time.time() - t_start:.0f}초 걸림. 오디오 믹스 중…')
    wav = CACHE / '_audio.wav'
    mix_audio(State.audio, resolved, t_from, t_to, wav)
    name = 'FollowMyLine_Promo.mp4' if (t_from == 0 and t_to >= DURATION) else f'FollowMyLine_Promo_{t_from:g}-{t_to:g}s.mp4'
    final = OUT / name
    run([FFMPEG, '-y', '-loglevel', 'error', '-i', str(video), '-i', str(wav), '-map', '0:v', '-map', '1:a',
         '-c:v', 'copy', '-c:a', 'aac', '-b:a', '192k', '-shortest', '-movflags', '+faststart', str(final)])
    print(f'완료: {final}')


def main():
    sys.stdout.reconfigure(line_buffering=True)
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = ap.add_subparsers(dest='cmd', required=True)
    s = sub.add_parser('serve')
    s.add_argument('--port', type=int, default=8765)
    r = sub.add_parser('render')
    r.add_argument('--from', dest='from_', type=float, default=0.0)
    r.add_argument('--to', type=float, default=DURATION)
    r.add_argument('--port', type=int, default=0)
    a = ap.parse_args()
    {'serve': cmd_serve, 'render': cmd_render}[a.cmd](a)


if __name__ == '__main__':
    main()
