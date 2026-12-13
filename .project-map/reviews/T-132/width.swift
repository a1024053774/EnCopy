import AppKit
let name=CommandLine.arguments[1]
let base=URL(fileURLWithPath:CommandLine.arguments[2])
let dir=base.appendingPathComponent(name)
let log=try String(contentsOf:base.appendingPathComponent(name+".log"),encoding:.utf8)
func widths(_ file:String)->String{
    let img=NSBitmapImageRep(data:try! Data(contentsOf:dir.appendingPathComponent(file+".png")))!
    let p=img.bitmapData!
    func light(_ x:Int,_ y:Int)->Bool{
        let i=y*img.bytesPerRow+x*img.samplesPerPixel
        return Int(p[i])+Int(p[i+1])+Int(p[i+2])>635
    }
    if light(20,52) && light(570,52) {return "full"}
    if light(150,52) && light(445,52) {return "narrow"}
    return "field"
}
let records=log.split(separator:"\n").map{$0.split(separator:" ").map(String.init)}
var samples=[(String,String)]()
for parts in records{
    if parts[0]=="sample"{samples.append((parts[1],parts[2]))}
    if parts[1]=="frames"{
        if parts[0].contains("open") {
            var widthsLog=[String]()
            for (n,t) in samples {
                let state=widths(parts[0]+"-sample-"+n)
                widthsLog.append("\(n):\(t)=\(state)")
                if state=="full" {break}
            }
            print(parts[0],widthsLog.joined(separator:" "))
        }
        samples=[]
    }
}
