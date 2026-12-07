namespace FileTrace.Data;

/// <summary>Database schema and ordered migrations (PRAGMA user_version).</summary>
internal static class Schema
{
    public static readonly string[] Migrations =
    [
        // v1
        """
        CREATE TABLE meta(key TEXT PRIMARY KEY, value TEXT) WITHOUT ROWID;

        CREATE TABLE volumes(
            id INTEGER PRIMARY KEY,
            volume_key TEXT NOT NULL UNIQUE,
            guid_path TEXT,
            serial INTEGER NOT NULL DEFAULT 0,
            label TEXT NOT NULL DEFAULT '',
            file_system TEXT NOT NULL DEFAULT '',
            mount_point TEXT,
            drive_kind INTEGER NOT NULL DEFAULT 0,
            total_size INTEGER NOT NULL DEFAULT 0,
            free_space INTEGER NOT NULL DEFAULT 0,
            is_connected INTEGER NOT NULL DEFAULT 0,
            tracking_enabled INTEGER NOT NULL DEFAULT 1,
            tracking_mode INTEGER NOT NULL DEFAULT 0,
            status INTEGER NOT NULL DEFAULT 0,
            status_detail TEXT,
            journal_id INTEGER,
            next_usn INTEGER,
            resume_usn INTEGER,
            journal_first_usn INTEGER,
            journal_max_size INTEGER,
            journal_oldest_time INTEGER,
            root_frn INTEGER,
            dirs_ready INTEGER NOT NULL DEFAULT 0,
            history_imported INTEGER NOT NULL DEFAULT 0,
            first_seen INTEGER NOT NULL,
            last_seen INTEGER NOT NULL,
            last_event_time INTEGER
        );

        CREATE TABLE dirs(
            volume_id INTEGER NOT NULL,
            frn INTEGER NOT NULL,
            parent_frn INTEGER NOT NULL,
            name TEXT NOT NULL,
            PRIMARY KEY(volume_id, frn)
        ) WITHOUT ROWID;

        CREATE TABLE files(
            id INTEGER PRIMARY KEY,
            volume_id INTEGER NOT NULL,
            frn INTEGER,
            is_dir INTEGER NOT NULL DEFAULT 0,
            name TEXT NOT NULL COLLATE PATH,
            ext TEXT NOT NULL DEFAULT '',
            rel_path TEXT NOT NULL COLLATE PATH,
            size INTEGER,
            first_seen INTEGER NOT NULL,
            last_seen INTEGER NOT NULL,
            state INTEGER NOT NULL DEFAULT 0,
            deleted_at INTEGER,
            recycle_path TEXT,
            hash TEXT,
            confidence INTEGER NOT NULL DEFAULT 3,
            linked_file_id INTEGER,
            link_kind INTEGER NOT NULL DEFAULT 0
        );
        CREATE UNIQUE INDEX ix_files_frn ON files(volume_id, frn) WHERE frn IS NOT NULL;
        CREATE INDEX ix_files_path ON files(volume_id, rel_path);
        CREATE INDEX ix_files_name ON files(name);
        CREATE INDEX ix_files_ext ON files(ext, last_seen);
        CREATE INDEX ix_files_last_seen ON files(last_seen);
        CREATE INDEX ix_files_deleted ON files(state, deleted_at);

        CREATE TABLE names(
            id INTEGER PRIMARY KEY,
            file_id INTEGER NOT NULL,
            name TEXT NOT NULL,
            rel_path TEXT NOT NULL COLLATE PATH,
            from_time INTEGER NOT NULL,
            to_time INTEGER
        );
        CREATE INDEX ix_names_file ON names(file_id, from_time);
        CREATE INDEX ix_names_path ON names(rel_path);
        CREATE VIRTUAL TABLE names_fts USING fts5(name, rel_path, content='names', content_rowid='id', tokenize='trigram');
        CREATE TRIGGER names_ai AFTER INSERT ON names BEGIN
            INSERT INTO names_fts(rowid, name, rel_path) VALUES (new.id, new.name, new.rel_path);
        END;
        CREATE TRIGGER names_ad AFTER DELETE ON names BEGIN
            INSERT INTO names_fts(names_fts, rowid, name, rel_path) VALUES ('delete', old.id, old.name, old.rel_path);
        END;
        CREATE TRIGGER names_au AFTER UPDATE OF name, rel_path ON names BEGIN
            INSERT INTO names_fts(names_fts, rowid, name, rel_path) VALUES ('delete', old.id, old.name, old.rel_path);
            INSERT INTO names_fts(rowid, name, rel_path) VALUES (new.id, new.name, new.rel_path);
        END;

        CREATE TABLE events(
            id INTEGER PRIMARY KEY,
            file_id INTEGER,
            volume_id INTEGER,
            time INTEGER NOT NULL,
            kind INTEGER NOT NULL,
            is_dir INTEGER NOT NULL DEFAULT 0,
            old_path TEXT COLLATE PATH,
            new_path TEXT COLLATE PATH,
            size INTEGER,
            usn INTEGER NOT NULL DEFAULT 0,
            source INTEGER NOT NULL,
            confidence INTEGER NOT NULL,
            detail TEXT
        );
        CREATE INDEX ix_events_file ON events(file_id, time);
        CREATE INDEX ix_events_time ON events(time);
        CREATE INDEX ix_events_new ON events(volume_id, new_path);
        CREATE INDEX ix_events_old ON events(volume_id, old_path);

        CREATE TABLE gaps(
            id INTEGER PRIMARY KEY,
            volume_id INTEGER,
            start_time INTEGER NOT NULL,
            end_time INTEGER NOT NULL,
            reason TEXT NOT NULL,
            detail TEXT
        );
        CREATE INDEX ix_gaps_time ON gaps(start_time);

        CREATE TABLE commands(
            id INTEGER PRIMARY KEY,
            kind TEXT NOT NULL,
            arg TEXT,
            created INTEGER NOT NULL,
            done INTEGER NOT NULL DEFAULT 0,
            result TEXT
        );

        CREATE TABLE snapshots(
            volume_id INTEGER NOT NULL,
            rel_path TEXT NOT NULL COLLATE PATH,
            size INTEGER NOT NULL,
            mtime INTEGER NOT NULL,
            is_dir INTEGER NOT NULL,
            PRIMARY KEY(volume_id, rel_path)
        ) WITHOUT ROWID;
        """,
    ];
}
