ALTER TABLE recipe_revisions ADD COLUMN revision_number INTEGER;

DROP TRIGGER recipe_revisions_immutable_update;

UPDATE recipe_revisions AS current
SET revision_number = (
    SELECT COUNT(*)
    FROM recipe_revisions AS earlier
    WHERE earlier.recipe_id = current.recipe_id
      AND earlier.id <= current.id
);

CREATE TRIGGER recipe_revisions_immutable_update BEFORE UPDATE ON recipe_revisions
BEGIN
    SELECT RAISE(ABORT, 'Recipe revisions are immutable');
END;

CREATE UNIQUE INDEX recipe_revisions_number ON recipe_revisions(recipe_id, revision_number);
