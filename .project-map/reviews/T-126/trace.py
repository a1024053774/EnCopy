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
    extra="func threadMS() -> Double { Double(clock_gettime_nsec_np(CLOCK_THREAD_CPUTIME_ID))/1e6 }\n"+extra.replace("1...3","1...6")
    p=p.replace('@main struct Bench',extra+'\n@main struct Bench').replace('            measureBasket(Line','            exercise(Line')
    f.write_text(p)
    f=d/'Sources/EnCopy/Line.swift'
    s=f.read_text().replace('        let before = fill.visible','''        let stamp = uptimeMS()
        defer { if !first { maxSlice = max(maxSlice,uptimeMS()-stamp) } }
        let before = fill.visible''')
    s=s.replace('        let stamp = uptimeMS()', '''        let stamp = uptimeMS()
        let cpuStart = threadMS()
        var largest = 0.0, slowPart = "other", slowID: Int64 = 0
        var lastTime = stamp
        func sample(_ label: String,_ id: Int64 = 0) {
            let now = uptimeMS()
            if now - lastTime > largest { largest = now-lastTime; slowPart=label; slowID=id }
            lastTime=now
        }
        defer {
            sample("publish")
            if uptimeMS()-stamp > 15 { print(String(format:"SLOW first=%d wall=%.2f cpu=%.2f max=%.2f %@ id=%lld visible=%d",first ? 1 : 0,uptimeMS()-stamp,threadMS()-cpuStart,largest,slowPart,slowID,fill.visible)) }
        }''')
    s=s.replace('            switch fill.scan.step() {','            let next = fill.scan.step(); sample("step"); switch next {')
    s=s.replace('                    fill.add(cached.row,', '                    sample("access",id); fill.add(cached.row,')
    s=s.replace('                        let row = BasketRow(url: item.url, used: item.used, app: item.app)', '                        sample("details",id); let row = BasketRow(url: item.url, used: item.used, app: item.app)')
    s=s.replace('                        basketCache?.entries[id] = (row, kind)', '                        sample("kind",id); basketCache?.entries[id] = (row, kind); sample("cache",id)')
    s=s.replace('            if done { break }','            sample("group"); if done { break }')
    f.write_text(s)
    f=d/'Sources/EnCopy/History.swift'
    s=f.read_text().replace('        var found = Found()', '        fullSearches += 1\n        var found = Found()')
    f.write_text(s)
    env=dict(os.environ)
    env.pop('SDKROOT',None)
    sp.run(['bash','scripts/perf.sh','basket','50000'],cwd=d,env=env,check=True)
