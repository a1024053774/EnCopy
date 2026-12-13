.bail on
CREATE TABLE item (id INTEGER PRIMARY KEY, path TEXT NOT NULL UNIQUE, hash BLOB NOT NULL, modified REAL NOT NULL, used REAL NOT NULL, app TEXT, ttl REAL, shrunk INTEGER NOT NULL DEFAULT 0, ocr_modified REAL);
CREATE INDEX item_hash ON item(hash);
CREATE INDEX item_used ON item(used DESC, id DESC);
CREATE VIRTUAL TABLE item_text USING fts5(text,tokenize='trigram');
WITH RECURSIVE ids(i) AS (VALUES (1) UNION ALL SELECT i+1 FROM ids WHERE i<50000)
INSERT INTO item(id,path,hash,modified,used) SELECT i,'Notes/'||i,x'00',i,i FROM ids;
INSERT INTO item_text(rowid,text) SELECT id,'item '||id||' normal contents'||CASE WHEN id>49848 THEN ' zz' ELSE '' END||CASE WHEN id<153 THEN ' xx' ELSE '' END FROM item;
SELECT COUNT(*),sum(instr(text,'zz')>0),sum(instr(text,'xx')>0) FROM item_text;
.parameter init
.timer on
.print zz
SELECT count(*) FROM (SELECT item.path, item.used, item.app, item_text.text FROM item CROSS JOIN item_text WHERE item.id = item_text.rowid AND item.ttl IS NULL AND instr(item_text.text, 'zz') > 0 ORDER BY item.used DESC, item.id DESC LIMIT 152);
SELECT count(*) FROM (SELECT item.path, item.used, item.app, item_text.text FROM item CROSS JOIN item_text WHERE item.id = item_text.rowid AND item.ttl IS NULL AND instr(item_text.text, 'zz') > 0 ORDER BY item.used DESC, item.id DESC LIMIT 152);
SELECT count(*) FROM (SELECT item.path, item.used, item.app, item_text.text FROM item CROSS JOIN item_text WHERE item.id = item_text.rowid AND item.ttl IS NULL AND instr(item_text.text, 'zz') > 0 ORDER BY item.used DESC, item.id DESC LIMIT 152);
.print xx
SELECT count(*) FROM (SELECT item.path, item.used, item.app, item_text.text FROM item CROSS JOIN item_text WHERE item.id = item_text.rowid AND item.ttl IS NULL AND instr(item_text.text, 'xx') > 0 ORDER BY item.used DESC, item.id DESC LIMIT 152);
SELECT count(*) FROM (SELECT item.path, item.used, item.app, item_text.text FROM item CROSS JOIN item_text WHERE item.id = item_text.rowid AND item.ttl IS NULL AND instr(item_text.text, 'xx') > 0 ORDER BY item.used DESC, item.id DESC LIMIT 152);
SELECT count(*) FROM (SELECT item.path, item.used, item.app, item_text.text FROM item CROSS JOIN item_text WHERE item.id = item_text.rowid AND item.ttl IS NULL AND instr(item_text.text, 'xx') > 0 ORDER BY item.used DESC, item.id DESC LIMIT 152);
.print 龘
SELECT count(*) FROM (SELECT item.path, item.used, item.app, item_text.text FROM item CROSS JOIN item_text WHERE item.id = item_text.rowid AND item.ttl IS NULL AND instr(item_text.text, '龘') > 0 ORDER BY item.used DESC, item.id DESC LIMIT 152);
SELECT count(*) FROM (SELECT item.path, item.used, item.app, item_text.text FROM item CROSS JOIN item_text WHERE item.id = item_text.rowid AND item.ttl IS NULL AND instr(item_text.text, '龘') > 0 ORDER BY item.used DESC, item.id DESC LIMIT 152);
SELECT count(*) FROM (SELECT item.path, item.used, item.app, item_text.text FROM item CROSS JOIN item_text WHERE item.id = item_text.rowid AND item.ttl IS NULL AND instr(item_text.text, '龘') > 0 ORDER BY item.used DESC, item.id DESC LIMIT 152);
