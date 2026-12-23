"""Uçtan uca görüntü gecikmesi: robotun LED'ini yakıp söndürür, parlaklığın H.264 akışında PC'ye ne zaman ulaştığını ölçer.
Motor komutu göndermez. Süre şunları kapsar: LED komutunun gidişi + röle + kamera pozlama/USB + kodlama + ağ + çözme.
  python tools/goruntu_gecikmesi_olc.py <robot_ip> [tekrar]"""
import asyncio, json, sys, time, numpy as np, av, websockets
ip, tekrar = sys.argv[1], int(sys.argv[2]) if len(sys.argv) > 2 else 12
P, boy = [], []   # (varış, kare_no, küçültülmüş Y)

async def video(dur):
    cz = av.CodecContext.create("h264", "r"); cz.options = {"flags": "low_delay"}; cz.thread_count = 1
    async with websockets.connect("ws://%s:8080/goruntu-h264?sayac=1" % ip, max_size=None, compression=None) as w:
        while not dur.is_set():
            b = await w.recv(); t = time.perf_counter(); no = int.from_bytes(b[1:5], "little"); boy.append((t, len(b), b[0]))
            for k in cz.decode(av.Packet(b[5:])):
                P.append((t, no, k.to_ndarray(format="gray")[:640:8, ::8].astype(np.float32)))

async def main():
    dur = asyncio.Event(); g = asyncio.create_task(video(dur)); olay = []
    while len(P) < 45: await asyncio.sleep(.1)
    async with websockets.connect("ws://%s:8080/kontrol" % ip) as k:
        async def bos():
            async for _ in k: pass
        b = asyncio.create_task(bos())
        for i in range(tekrar):
            acik = i % 2 == 0
            olay.append((time.perf_counter(), acik)); await k.send(json.dumps({"t": "led", "acik": acik}))
            await asyncio.sleep(1.2 + .037 * i)
        await k.send(json.dumps({"t": "led", "acik": False})); b.cancel()
    await asyncio.sleep(.5); dur.set(); await g
    T = np.array([p[0] for p in P]); Y = np.stack([p[2] for p in P]); sure = []
    a = [np.median(Y[(T > o[0] + .8) & (T < o[0] + 1.1)], 0) for o in olay]
    fark = np.mean([x - y for x, y in zip(a[0::2], a[1::2])], 0); mask = np.abs(fark) > np.percentile(np.abs(fark), 98)
    s = (Y * np.sign(fark) * mask).sum((1, 2)) / mask.sum()
    for (t, acik), son in zip(olay[1:], a[1:]):
        i = np.where(T < t)[0][-1]; s0 = np.median(s[max(0, i - 5):i + 1]); s1 = (son * np.sign(fark) * mask).sum() / mask.sum()
        j = next((j for j in range(i, len(s)) if (s[j] - s0) / (s1 - s0) > .5), None)
        if j is not None: sure.append((T[j] - t) * 1e3)
    d = np.diff([x[0] for x in boy]) * 1e3
    print("LED farkı %.1f | uçtan uca ms: medyan %.0f  en az %.0f  en çok %.0f (%d ölçüm)" % (np.abs(fark[mask]).mean(), np.median(sure), min(sure), max(sure), len(sure)))
    print("kare %d, %.1f fps, aralık p50 %.0f p95 %.0f en çok %.0f ms, %.1f Mbit, atlanan no %d" % (len(boy), 1000 / d.mean(), *np.percentile(d, [50, 95]), d.max(),
          sum(x[1] for x in boy) * 8 / (boy[-1][0] - boy[0][0]) / 1e6, sum(max(0, y[1] - x[1] - 1) for x, y in zip(P, P[1:]))))
asyncio.run(main())
