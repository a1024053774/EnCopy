import AppKit
import Foundation

let input=URL(fileURLWithPath:CommandLine.arguments[1])
func ink(_ n:String) -> Set<Int> {
    let img=NSBitmapImageRep(data:try! Data(contentsOf:input.appendingPathComponent(n+".png")))!
    precondition(img.pixelsWide==600 && img.pixelsHigh==310 && img.bitsPerSample==8 && img.samplesPerPixel>=3)
    var set=Set<Int>()
    let p=img.bitmapData!
    for y in 72..<144 { for x in 86..<283 {
        let i=y*img.bytesPerRow+x*img.samplesPerPixel
        if Int(p[i])+Int(p[i+1])+Int(p[i+2])<315 {set.insert(y*600+x)}
    }}
    return set
}
for l in String(data:FileHandle.standardInput.readDataToEndOfFile(),encoding:.utf8)!.split(separator:"\n"){
    let words=l.split(separator:" ").map(String.init)
    let target=ink(words[1]).filter{(110..<129).contains($0/600)}
    precondition(target.count>100)
    var readable=false,stable=false
    for e in words.dropFirst(2) {
        let parts=e.split(separator:":")
        let pixels=ink(String(parts[0]))
        var best=0.0,dy=0
        for offset in -35...15 {
            let section=Set(pixels.compactMap {p->Int? in
                let y=p/600-offset
                return (110..<129).contains(y) ? p-offset*600 : nil
            })
            let score=Double(target.intersection(section).count)/Double(target.union(section).count)
            if score>best {best=score;dy=offset}
            if offset==0 && score>=0.90 && !stable {
                print(words[0],"placed",e,String(format:"%.2f",score))
                stable=true
            }
        }
        if best>=0.75 && !readable {
            print(words[0],"text",e,dy,String(format:"%.2f",best))
            readable=true
        }
        if readable && stable {break}
    }
    if !readable || !stable { print(words[0],"incomplete") }
}
