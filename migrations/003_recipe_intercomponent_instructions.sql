DROP TRIGGER recipe_revisions_immutable_update;

UPDATE recipe_revisions
SET content = json_set(content, '$.AfterInstructions', json('[]'))
WHERE json_type(content, '$.AfterInstructions') IS NULL;

CREATE TRIGGER recipe_revisions_immutable_update BEFORE UPDATE ON recipe_revisions
BEGIN
    SELECT RAISE(ABORT, 'Recipe revisions are immutable');
END;
