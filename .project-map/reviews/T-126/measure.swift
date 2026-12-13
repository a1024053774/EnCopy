@MainActor func measureReads(_ db:OpaquePointer) {
    func stat(_ op:Int32,reset:Int32=0)->Int32 {
        var val:Int32=0, high:Int32=0
        precondition(sqlite3_db_status(db,op,&val,&high,reset)==SQLITE_OK)
        return val
    }
    var ptr:OpaquePointer?
    precondition(sqlite3_prepare_v2(db,"PRAGMA cache_size",-1,&ptr,nil)==SQLITE_OK && sqlite3_step(ptr)==SQLITE_ROW)
    let initial=sqlite3_column_int(ptr,0)
    sqlite3_finalize(ptr)
    for size in [initial,-16384,-16384,initial,initial,-16384] {
        precondition(sqlite3_exec(db,"PRAGMA cache_size=\(size)",nil,nil,nil)==SQLITE_OK)
        for word in ["龘","a"] {
            let sql="SELECT item.id, item.ttl IS NULL AND instr(item_text.text,'\(word)')>0 FROM item LEFT JOIN item_text ON item_text.rowid=item.id ORDER BY item.used DESC,item.id DESC"
            precondition(sqlite3_prepare_v2(db,sql,-1,&ptr,nil)==SQLITE_OK)
            _=stat(SQLITE_DBSTATUS_CACHE_MISS,reset:1)
            var matched=0, count=0, worst=0.0
            let start=DispatchTime.now().uptimeNanoseconds
            var prev=start
            while true {
                let status=sqlite3_step(ptr)
                if status==SQLITE_DONE {break}
                precondition(status==SQLITE_ROW)
                count+=1
                matched+=Int(sqlite3_column_int(ptr,1))
                if count.isMultiple(of:32){
                    let now=DispatchTime.now().uptimeNanoseconds
                    worst=max(worst,Double(now-prev)/1e6)
                    prev=now
                }
            }
            let total=Double(DispatchTime.now().uptimeNanoseconds-start)/1e6
            precondition(count==50000 && matched==(word=="龘" ? 0 : 47937))
            print(String(format:"cache %d %@ rows %d hits %d ms %.2f worst32 %.2f misses %d cacheMiB %.2f",size,word,count,matched,total,worst,stat(SQLITE_DBSTATUS_CACHE_MISS),Double(stat(SQLITE_DBSTATUS_CACHE_USED))/1048576))
            fflush(stdout)
            sqlite3_finalize(ptr)
        }
    }
}
