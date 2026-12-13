.bail on
CREATE TABLE item (id INTEGER PRIMARY KEY, path TEXT NOT NULL UNIQUE, hash BLOB NOT NULL, modified REAL NOT NULL, used REAL NOT NULL, app TEXT, ttl REAL, shrunk INTEGER NOT NULL DEFAULT 0, ocr_modified REAL);
CREATE INDEX item_hash ON item(hash);
CREATE INDEX item_used ON item(used DESC, id DESC);
CREATE VIRTUAL TABLE item_text USING fts5(text,tokenize='trigram');
WITH RECURSIVE ids(i) AS (VALUES (1) UNION ALL SELECT i+1 FROM ids WHERE i<50000)
INSERT INTO item(id,path,hash,modified,used) SELECT i,'Notes/'||i,x'00',i,i FROM ids;
INSERT INTO item_text(rowid,text) SELECT id,'item '||id||' normal contents'||CASE WHEN id>49848 THEN ' zz' ELSE '' END||CASE WHEN id<153 THEN ' xx' ELSE '' END FROM item;
SELECT COUNT(*),sum(instr(text,'zz')>0),sum(instr(text,'xx')>0) FROM item_text;
UPDATE item SET used=(id*32179)%50000;
.timer on
.print indexed
EXPLAIN QUERY PLAN SELECT item.path, item_text.text FROM item_text JOIN item ON item.id = item_text.rowid WHERE instr(item_text.text, 'a') > 0 ORDER BY item.used DESC, item.id DESC;
SELECT COUNT(*) FROM (SELECT item.path, item_text.text FROM item_text JOIN item ON item.id = item_text.rowid WHERE instr(item_text.text, 'a') > 0 ORDER BY item.used DESC, item.id DESC);
SELECT COUNT(*) FROM (SELECT item.path, item_text.text FROM item_text JOIN item ON item.id = item_text.rowid WHERE instr(item_text.text, 'a') > 0 ORDER BY item.used DESC, item.id DESC);
SELECT COUNT(*) FROM (SELECT item.path, item_text.text FROM item_text JOIN item ON item.id = item_text.rowid WHERE instr(item_text.text, 'a') > 0 ORDER BY item.used DESC, item.id DESC);
DROP INDEX item_used;
.print unindexed
EXPLAIN QUERY PLAN SELECT item.path, item_text.text FROM item_text JOIN item ON item.id = item_text.rowid WHERE instr(item_text.text, 'a') > 0 ORDER BY item.used DESC, item.id DESC;
SELECT COUNT(*) FROM (SELECT item.path, item_text.text FROM item_text JOIN item ON item.id = item_text.rowid WHERE instr(item_text.text, 'a') > 0 ORDER BY item.used DESC, item.id DESC);
SELECT COUNT(*) FROM (SELECT item.path, item_text.text FROM item_text JOIN item ON item.id = item_text.rowid WHERE instr(item_text.text, 'a') > 0 ORDER BY item.used DESC, item.id DESC);
SELECT COUNT(*) FROM (SELECT item.path, item_text.text FROM item_text JOIN item ON item.id = item_text.rowid WHERE instr(item_text.text, 'a') > 0 ORDER BY item.used DESC, item.id DESC);
