from pathlib import Path
import tempfile,subprocess as sp,os,shutil
with tempfile.TemporaryDirectory(prefix='encopy-t130-') as t:
    d=Path(t)
    for name in ['Sources','scripts']:shutil.copytree(name,d/name)
    f=d/'scripts/perf.swift'
    s=f.read_text().replace('@main struct Bench',Path(__file__).with_name('measure.swift').read_text()+'\n@main struct Bench')
    f.write_text(s.replace('            measureBasket(Line(pasteboard: pb, desktop: DataFolder.url, history: h), history: h, count: n)','            h.probeReads()'))
    f=d/'Sources/EnCopy/History.swift'
    f.write_text(f.read_text()+'\nextension History { func probeReads() { measureReads(db!) } }\n')
    env=dict(os.environ)
    env.pop('SDKROOT',None)
    sp.run(['bash','scripts/perf.sh','basket','50000'],cwd=d,env=env,check=True)
