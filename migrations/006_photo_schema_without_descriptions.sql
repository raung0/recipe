CREATE TABLE recipe_photos_new (
    id INTEGER PRIMARY KEY,
    recipe_id INTEGER NOT NULL REFERENCES recipes(id),
    uploader_id INTEGER NOT NULL REFERENCES accounts(id),
    created_at TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ', 'now')),
    width INTEGER NOT NULL CHECK (width BETWEEN 1 AND 1600),
    height INTEGER NOT NULL CHECK (height BETWEEN 1 AND 1600),
    image BLOB NOT NULL,
    removed INTEGER NOT NULL DEFAULT 0 CHECK (removed IN (0, 1))
);

INSERT INTO recipe_photos_new (id, recipe_id, uploader_id, created_at, width, height, image, removed)
SELECT id, recipe_id, uploader_id, created_at, width, height, image, removed FROM recipe_photos;

DROP TABLE recipe_photos;
ALTER TABLE recipe_photos_new RENAME TO recipe_photos;
CREATE INDEX recipe_photos_recipe ON recipe_photos(recipe_id, id);
