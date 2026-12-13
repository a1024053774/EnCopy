import os,tempfile,pathlib,subprocess as sp,sys,shutil
with tempfile.TemporaryDirectory(prefix="encopy-t125-") as tmp:
    d=pathlib.Path(tmp)
    for name in ["Sources","scripts"]: shutil.copytree(name,d/name)
    perf=d/'scripts/perf.swift'
    checks=(d/'scripts/checks.swift').read_text()
    fragment=checks[checks.index('    func checkProgressiveBasket()'):checks.index('    /// T-122:')]
    if 'func endSearch()' not in (d/'Sources/EnCopy/Line.swift').read_text():
        app=(d/'Sources/EnCopy/AppDelegate.swift').read_text()
        closing=app.split('    private func endSearch(tuckAway: Bool) {')[1].split('        searchBar.hide()')[0]
        fragment=fragment.replace("        line.endSearch()",closing)
    boiler=checks[checks.index('struct CheckFailed'):checks.index('    func png(')]
    source=perf.read_text().replace('@main struct Bench',boiler+fragment+'    func cleanUp() { pasteboard.releaseGlobally() }\n}\n@main struct Bench')
    source=source.replace('            print("# ','            if ProcessInfo.processInfo.environment["ENCOPY_PROBE"] != nil {\n                if n == 600 {\n                    let checks = Checks(root: DataFolder.url)\n                    do { try checks.checkProgressiveBasket() } catch { print("FAIL",error); checks.cleanUp(); exit(1) }\n                    checks.cleanUp()\n                }\n                break\n            }\n'+'            print("# ',1)
    perf.write_text(source)
    env=dict(os.environ)
    env.pop("SDKROOT",None)
    shell=d/"scripts/perf.sh"
    shell.write_text(shell.read_text().replace("swiftc -module-name","swiftc -j 4 -module-name"))
    for n in sys.argv[1:]:
        sp.run(['bash','scripts/perf.sh','db',n],cwd=d,env=dict(env,ENCOPY_PROBE='1'),check=True)
