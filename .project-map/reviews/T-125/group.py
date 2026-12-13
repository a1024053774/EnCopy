import tempfile, pathlib, os, subprocess as sp
probe = r'''
            func waitForFill() {
                for _ in 0..<1000 where line.basketFilling { pump(0.01) }
                precondition(!line.basketFilling)
            }
            line.openBasket()
            waitForFill()
            precondition(line.basketRows.count == 50000)
            dump.append(line.basketGroups.map { group in group.title + "\n" + group.rows.map { $0.url.lastPathComponent }.joined(separator:"\n") }.joined(separator:"\n"))
            line.closeBasket()
            row("open basket list complete",5) {
                line.openBasket()
                waitForFill()
                line.closeBasket()
            }
            line.openBasket()
            waitForFill()
            for q in ["a","发票","performance","龘"] {
                row("first batch " + q,5) { line.query=q }
                waitForFill()
                let before = DispatchTime.now().uptimeNanoseconds
                line.query=q
                let start = DispatchTime.now().uptimeNanoseconds
                print(q,"first ms",Double(start-before)/1e6,"rows",line.basketRows.count)
                DispatchQueue.main.asyncAfter(deadline:.now()+0.18) {
                    let elapsed = Double(DispatchTime.now().uptimeNanoseconds-start)/1e6
                    print(q,"due ms 180, actual ms",elapsed,"late ms",elapsed-180,"rows",line.basketRows.count)
                    fflush(stdout)
                }
                pump(1.5)
                waitForFill()
            }
            line.query=""
            line.closeBasket()
            row("outside basket search a",5) { _ = h.search(["a"],onLine: [],limit:12) }
'''
with tempfile.TemporaryDirectory(prefix='encopy-dates-') as tmp:
    files=[]
    for commit in ('e1ab316','a16d26b'):
        d=pathlib.Path(tmp,commit)
        d.mkdir()
        sp.run(['tar','-x','-C',d],input=sp.check_output(['git','archive',commit,'Sources','scripts']), check=True)
        env=dict(os.environ)
        env.pop('SDKROOT',None)
        files.append(str(d)+'.txt')
        env['OUT']=files[-1]
        source=(d/'scripts/perf.swift').read_text()
        (d/'scripts/group.swift').write_text(source[:source.index('            print("# ')] + probe + source[source.index('        case "migrate-stress":'):])
        (d/'scripts/group.sh').write_text((d/'scripts/perf.sh').read_text().replace('scripts/perf.swift','scripts/group.swift'))
        print(commit,flush=True)
        sp.run(['bash','scripts/group.sh','db','50000'],cwd=d,env=env,check=True)
    sp.run(['wc','-l',*files])
    print('cmp grouping and order:',sp.run(['cmp',*files]).returncode)
