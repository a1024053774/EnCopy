from pathlib import Path
import tempfile,subprocess as sp,os,shutil
with tempfile.TemporaryDirectory(prefix='encopy-t126-') as t:
    d=Path(t)
    for name in ['Sources','scripts']:shutil.copytree(name,d/name)
    app=(d/'Sources/EnCopy/AppDelegate.swift').read_text()
    closing=app.split('    private func endSearch(tuckAway: Bool) {')[1].split('        searchBar.hide()')[0]
    f=d/'scripts/perf.swift'
    p=f.read_text()
    extra=Path(__file__).with_name('probe.swift').read_text().replace('/*closing*/',closing)
    p=p.replace('@main struct Bench',extra+'\n@main struct Bench').replace('            measureBasket(Line','            exercise(Line')
    f.write_text(p)
    f=d/'Sources/EnCopy/Line.swift'
    s=f.read_text().replace('        let before = fill.visible','''        let stamp = uptimeMS()
        defer { if !first { maxSlice = max(maxSlice,uptimeMS()-stamp) } }
        let before = fill.visible''')
    f.write_text(s)
    f=d/'Sources/EnCopy/History.swift'
    s=f.read_text().replace('        var found = Found()', '        fullSearches += 1\n        var found = Found()')
    f.write_text(s)
    env=dict(os.environ)
    env.pop('SDKROOT',None)
    sp.run(['bash','scripts/perf.sh','basket','50000'],cwd=d,env=env,check=True)
