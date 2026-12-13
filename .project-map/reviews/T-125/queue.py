"""Measure main-queue delivery separately from run-loop timer lateness."""
from pathlib import Path
import os
import shutil
import subprocess
import tempfile

with tempfile.TemporaryDirectory(prefix="encopy-queue-") as tmp:
    root = Path(tmp)
    for name in ("Sources","scripts"):
        shutil.copytree(name, root/name)
    line = root/"Sources/EnCopy/Line.swift"
    src = line.read_text()
    at = "        let deadline = DispatchTime.now() + .milliseconds(first ? 10 : 4)"
    assert src.count(at) == 1
    line.write_text(src.replace(at, """
        let entered = DispatchTime.now().uptimeNanoseconds
        defer {
            if !first {
                let elapsed = Double(DispatchTime.now().uptimeNanoseconds - entered) / 1e6
                worstSlice = max(worstSlice, elapsed)
            }
        }
""" + at))
    perf = root/"scripts/perf.swift"
    src = perf.read_text()
    src = src.replace("/// Measurements are separate:", """
@MainActor var worstSlice = 0.0
@MainActor final class QueueProbe {
    var worst = 0.0
    var count = 0
    let source = DispatchSource.makeTimerSource(queue: DispatchQueue.global(qos: .userInitiated))
    func start() {
        source.schedule(deadline: .now(), repeating: .milliseconds(5))
        source.setEventHandler { [weak self] in
            let sent = DispatchTime.now().uptimeNanoseconds
            DispatchQueue.main.async { [weak self] in
                guard let self else { return }
                self.count += 1
                self.worst = max(self.worst, Double(DispatchTime.now().uptimeNanoseconds - sent) / 1e6)
            }
        }
        source.resume()
    }
}
/// Measurements are separate:""")
    src = src.replace("        var previous = now(), worst", """        worstSlice = 0
        let probe = QueueProbe()
        probe.start()
        var previous = now(), worst""")
    src = src.replace("        let complete = now() - start", """        let complete = now() - start
        probe.source.cancel()""")
    src = src.replace("        precondition(!line.basketFilling && beats > 0)", """        precondition(!line.basketFilling && beats > 0 && probe.count > 0)
        print(String(format:"delivered %d, worst main queue ms %.2f, worst fill slice ms %.2f",probe.count,probe.worst,worstSlice))""")
    perf.write_text(src)
    env = dict(os.environ)
    env.pop("SDKROOT", None)
    env.pop("ENCOPY_CHECKS_SCREEN", None)
    for i in range(3):
        print("trial", i+1, flush=True)
        subprocess.run(["bash","scripts/perf.sh","basket","50000"], cwd=root, env=env, check=True)
