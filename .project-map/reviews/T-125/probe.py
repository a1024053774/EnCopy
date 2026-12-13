# From the repository root run python3 .project-map/reviews/T-125/probe.py
import tempfile, pathlib, os, subprocess as sp
root = pathlib.Path(__file__).resolve().parent
probe = r'''
            UserDefaults.standard.set(true, forKey: "soundOff")
            if n == 50000 {
                func timed(_ label: String, _ after: Double, _ action: () -> Void) {
                    let before = DispatchTime.now().uptimeNanoseconds
                    action()
                    let start = DispatchTime.now().uptimeNanoseconds
                    print(label, "first ms", Double(start-before)/1e6, "rows", line.basketRows.count)
                    DispatchQueue.main.asyncAfter(deadline: .now() + after) {
                        let elapsed = Double(DispatchTime.now().uptimeNanoseconds-start)/1e6
                        print(label, "main queue due ms", after*1000, "actual ms", elapsed, "late ms", elapsed-after*1000, "rows", line.basketRows.count)
                        fflush(stdout)
                    }
                    pump(2.5)
                }
                timed("cold open",0.06) { line.openBasket() }
                for q in ["a","发票","performance","龘"] {
                    timed(q,0.18) { line.query = q }
                }
                break
            }
            let sorted = h.kept().sorted { $0.used > $1.used }
            precondition(sorted.count == 600)
            let base = Date().addingTimeInterval(3600)
            let first = sorted[0].url
            let second = sorted[1].url
            h.setUsed(first,base)
            h.setUsed(second,base)
            line.revealed = true
            line.openBasket()
            let initial = line.basketRows.map(\.url)
            print("tie before", initial.prefix(2).map(\.lastPathComponent))
            pump(0.8)
            print("tie after", line.basketRows.prefix(2).map { $0.url.lastPathComponent }, "prefix stable", Array(line.basketRows.prefix(initial.count).map(\.url)) == initial)
            line.closeBasket()
            for (i,item) in sorted.enumerated() {
                h.setUsed(item.url, base.addingTimeInterval(Double(-i)))
            }
            line.openBasket()
            print("same-day group before",line.basketGroups.first!.rows.count)
            pump(0.8)
            print("same-day group after",line.basketGroups.first!.rows.count)
            line.moveBasketPick(1)
            precondition(line.basketPick == second)
            print("picked", second.lastPathComponent)
            line.search.onChange()
            pump(0.8)
            print("after index refresh",line.basketPick?.lastPathComponent ?? "nil", "still present",line.basketRows.contains { $0.url == second })
            let expected = try! String(contentsOf: second,encoding: .utf8)
            let unexpected = try! String(contentsOf: first,encoding: .utf8)
            Paster(line: line, isTrusted: {false}, send: { _ in fatalError() }).pastePicked(plain:true)
            let got = pb.string(forType: .string)
            print("private paste matches selected",got == expected,"matches first",got == unexpected)
            line.closeBasket()
            for item in sorted.prefix(160) { try! FileManager.default.removeItem(at: item.url) }
            line.openBasket()
            print("160 missing, initial rows",line.basketRows.count)
            pump(0.8)
            print("160 missing, final rows",line.basketRows.count)
'''
for commit, sizes in [('a16d26b',[600,50000]),('9f193e6',[600])]:
    with tempfile.TemporaryDirectory(prefix='encopy-verify-') as tmp:
        d=pathlib.Path(tmp)
        sp.run(['tar','-x','-C',d],input=sp.check_output(['git','archive',commit,'Sources','scripts']), check=True)
        env=dict(os.environ)
        env.pop('SDKROOT',None)
        env.pop('OUT',None)
        perf=d/'scripts/perf.swift'
        source=perf.read_text()
        (d/'scripts/probe.swift').write_text(source[:source.index('            print("# ')] + probe + source[source.index('        case "migrate-stress":'):])
        (d/'scripts/probe.sh').write_text((d/'scripts/perf.sh').read_text().replace('scripts/perf.swift','scripts/probe.swift'))
        for n in sizes:
            print(commit,n,flush=True)
            sp.run(['bash','scripts/probe.sh','db',str(n)],cwd=d,env=env,check=True)
