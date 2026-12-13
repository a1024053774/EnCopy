@MainActor var fullSearches = 0
@MainActor var maxSlice = 0.0
func uptimeMS() -> Double { Double(DispatchTime.now().uptimeNanoseconds)/1e6 }
@MainActor final class Monitor {
    var late=0.0, wait=0.0, last=0.0, ticks=0
    let timer=DispatchSource.makeTimerSource(queue: DispatchQueue.global(qos:.userInitiated))
    func run(_ name:String,_ action:()->Void) {
        timer.schedule(deadline:.now(),repeating:.milliseconds(5))
        timer.setEventHandler { [weak self] in
            let sent=uptimeMS()
            DispatchQueue.main.async { [weak self] in
                guard let self else {return}
                self.wait=max(self.wait,uptimeMS()-sent)
                self.ticks+=1
            }
        }
        timer.resume()
        last=uptimeMS()
        let heart=Timer.scheduledTimer(withTimeInterval:0.005,repeats:true) { _ in
            MainActor.assumeIsolated {
                let current=uptimeMS()
                self.late=max(self.late,current-self.last-5)
                self.last=current
            }
        }
        pump(0.012)
        let start=uptimeMS()
        maxSlice=0
        fullSearches=0
        action()
        let elapsed=uptimeMS()-start
        pump(0.015)
        heart.invalidate()
        timer.cancel()
        precondition(ticks>0)
        print(String(format:"%@ wall %.2f heartbeat %.2f queue %.2f slice %.2f searches %d ticks %d",name,elapsed,late,wait,maxSlice,fullSearches,ticks))
        fflush(stdout)
    }
}
@MainActor func exercise(_ line: Line, history: History, count: Int) {
    precondition(history.count==50000)
    func finish(){
        let end=uptimeMS()+30000
        while line.basketFilling && uptimeMS()<end {pump(0.002)}
        precondition(!line.basketFilling && !line.basketLoadFailed)
    }
    let historyURL = history.kept().first!.url
    line.revealed=true
    for n in 1...3 {
        Monitor().run("open-\(n)") { line.openBasket(); finish() }
        precondition(line.basketRows.count==50000)
        Monitor().run("type-\(n)") { line.query="a"; finish() }
        precondition(line.basketMatchCount==47937)
        Monitor().run("move-\(n)") {for _ in 0..<10 { line.verticalArrow(1) }}
        Monitor().run("empty-\(n)") {line.query="龘"; finish()}
        precondition(line.basketRows.isEmpty)
        Monitor().run("cancel-\(n)") {line.query="a";line.query="performance"; line.query="a"}
        precondition(line.basketFilling)
        Monitor().run("write-\(n)") {history.setUsed(historyURL,Date()); finish()}
        precondition(line.basketMatchCount==47937)
        if n != 1 {line.kindFilter = .text}
        Monitor().run("end-\(n)") {
            /*closing*/
        }
        precondition(!line.basketOpen && !line.basketFilling && line.query.isEmpty && line.kindFilter == nil && line.basketPick == nil)
    }
}
