import subprocess as sp
def src(rev,path):
    return sp.check_output(['git','show',rev+':'+path]).decode()
swift = '''
import Foundation
func L(_ s: String) -> String { s }
struct BasketRow { let used: Date; let name: String }
struct BasketGroup { let title: String; let rows: [BasketRow] }
'''
for name,c in [('Before','e1ab316'),('After','a16d26b')]:
    code=src(c,'Sources/EnCopy/Line.swift')
    times=code[code.index('    /// The group title for when'):code.index('    /// The unchanged rows')]
    group=code[code.index('    private func makeBasketGroups'):code.index('    /// The first screen of a long, unsearched list')]
    swift+='final class '+name+' {\n'+times+group+'''
    func output(_ rows: [BasketRow], _ clock: Date) -> String {
        let groups = makeBasketGroups(rows: rows, lineRows: [], now: clock)
        return groups.map { group in group.title + "\\n" + group.rows.map { $0.name }.joined(separator:"\\n") }.joined(separator:"\\n")
    }
}
'''
seed=src('a16d26b','scripts/perf.swift')
swift+=seed[seed.index('let zh ='):seed.index('func noisyPNG')]
swift+='''
let start = Calendar.current.date(from:DateComponents(year:2026,month:12,day:12))!
func seeded(_ clock: Date) -> [BasketRow] {
    let n = 50000
    var out = [BasketRow]()
'''
swift+=seed[seed.index('    var rng: UInt64 = 42'):seed.index('        FileManager.default.createFile(atPath: notes')]
swift+=r'''
        out.append(BasketRow(used: clock.addingTimeInterval(-Double(r(300*86400))),name:name))
    }
    return out.sorted { $0.used > $1.used }
}
let first = start.addingTimeInterval(9*3600+19*60+30)
let next = first.addingTimeInterval(120)
let rows=seeded(first), newer=seeded(next)
for clock in [start.addingTimeInterval(-1), first, start.addingTimeInterval(86400)] {
    let a=Before().output(rows,clock), b=After().output(rows,clock)
    print("fixed",clock,"rows",rows.count,"same groups and order",a==b)
}
let a=Before().output(rows,first), b=After().output(newer,next)
let linesA=a.components(separatedBy:"\n"), linesB=b.components(separatedBy:"\n")
if let i = (0..<min(linesA.count,linesB.count)).first(where: {linesA[$0] != linesB[$0]}) {
    let offset = zip(a.utf8,b.utf8).prefix(while: { $0.0 == $0.1 }).count+1
    print("shift by 120s, first difference",offset,"line",i+1,linesA[i],linesB[i])
}
print("same algorithm with 120s drift reproduces changed output",Before().output(newer,next)==b && b != a)
'''
sp.run(['swift','-'],input=swift.encode(),check=True)
