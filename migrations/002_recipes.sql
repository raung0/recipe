CREATE TABLE recipes (
    id INTEGER PRIMARY KEY,
    creator_id INTEGER NOT NULL REFERENCES accounts(id),
    created_at TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ', 'now')),
    current_revision_id INTEGER NOT NULL,
    FOREIGN KEY (id, current_revision_id) REFERENCES recipe_revisions(recipe_id, id) DEFERRABLE INITIALLY DEFERRED
);

CREATE TABLE recipe_revisions (
    id INTEGER PRIMARY KEY,
    recipe_id INTEGER NOT NULL REFERENCES recipes(id),
    editor_id INTEGER NOT NULL REFERENCES accounts(id),
    created_at TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ', 'now')),
    edit_summary TEXT NOT NULL,
    base_revision_id INTEGER,
    title TEXT NOT NULL CHECK (length(trim(title)) BETWEEN 1 AND 200),
    content TEXT NOT NULL CHECK (json_valid(content)),
    UNIQUE (recipe_id, id),
    FOREIGN KEY (recipe_id, base_revision_id) REFERENCES recipe_revisions(recipe_id, id)
);

CREATE INDEX recipe_revisions_recipe ON recipe_revisions(recipe_id, id);

CREATE TRIGGER recipe_revisions_immutable_update BEFORE UPDATE ON recipe_revisions
BEGIN
    SELECT RAISE(ABORT, 'Recipe revisions are immutable');
END;

CREATE TRIGGER recipe_revisions_immutable_delete BEFORE DELETE ON recipe_revisions
BEGIN
    SELECT RAISE(ABORT, 'Recipe revisions are immutable');
END;
