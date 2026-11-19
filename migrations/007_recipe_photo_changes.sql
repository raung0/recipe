CREATE TABLE recipe_photo_changes (
    revision_id INTEGER NOT NULL REFERENCES recipe_revisions(id),
    photo_id INTEGER NOT NULL REFERENCES recipe_photos(id),
    visible INTEGER NOT NULL CHECK (visible IN (0, 1)),
    PRIMARY KEY (revision_id, photo_id)
);

CREATE INDEX recipe_photo_changes_photo ON recipe_photo_changes(photo_id, revision_id);
