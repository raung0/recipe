public recipe booru, wiki style.

routes:

- / -> jsut search bar in middle and buttons. title/logo in middle top, below <a>s
- /browse
  urlparams:
  - q? -> search query
  - s?=a|d -> sort ascending/descending
  - t?=r|d|t -> sort type, relevancy, date, raTing
- /login -> login duh
- /register -> make account
- /logout -> logout duh
- /recipe/new -> submit recipe
- /recipe/id -> recipe details
- /recipe/id/edit -> edit recipe
- /recipe/id/history -> revisions, diffs, revert
- /recipe/id/variant -> make a variant from an existing revision
- /recipe/id/images -> contributed images, upload
- /user/id -> user page, has editable things if id == user_id

user data:
  username/pass, counters (posts, comments etc), role (user/mod/admin)

recipe data:
  title, servings/yield, prep/cook/total time (optional), ingredient groups, ordered steps,
  notes (optional), sources/attribution, tags, comments, ratings, creator, timestamps,
  parent recipe (optional), variant explanation (if variant), tabular notation (optional)

ingredient data:
  name, quantity (optional), unit (optional), preparation note, optional ingredient flag
  quantities can be fractions, ranges, "to taste" etc

wiki shit:
- anyone can browse, registered users can submit/edit recipes and tags, contribute images
- recipes aren't owned by whoever submitted them
- revisions store content, editor, timestamp, edit summary, base revision
- content includes ingredients, steps, tags, variant links and tabular notation
- history/diffs, reverting makes a new revision instead of deleting history
- stale edits show a conflict instead of overwriting someone else's changes
- mods can protect pages, revert vandalism, remove spam, handle reports

variants:
- intentional changes get their own recipe, fixes/clarifications are just edits
- variant is a complete recipe, not just "do the original but use tofu"
- copy an existing revision into a draft, keep source recipe/revision attribution
- edits don't propagate between recipes
- link to parent and variants on recipe pages, no circular relationships

image data:
  recipe, media hash, media opt hash, media metadata, uploader, caption, credit, timestamp
- images are optional, multiple people can contribute to the same recipe
- select a cover for browse results, log who changed it
- images belong to the specific recipe/variant, can be reported separately

tabular recipe notation:
- optional, inspired by cookingforengineers.com
- ingredients and numbered steps still required
- shows preparation/operations and where ingredients or mixtures combine
- part of wiki revisions, validate references when ingredients/steps change
- standard/table view toggle if present, both printable
- scroll horizontally on small screens, don't shrink text to nothing
- variants can copy/edit the table independently

tag data:
  name, category (ingredient, cuisine, dish type, method, equipment, dietary, general, meta), aliases


frontend tech:
- tailwind, plain css

frontend:
- logo at top left, on the right login/register/account/logout buttons
- below those things, search bar and filters (centered)
- below those, split in two.
  - left has suggested tags
  - right has grid of results, below grid: pagination
- result cards show title, time if known, tags, optional image. no image -> text card
- recipe page has ingredients/instructions first, gallery/notes/attribution below
- edit/history, variants, comments/ratings, report button
- usable on mobile and when printed

backend shit:
- sqlite
- giraffe

search expressions:

```
expr = expr_leaf
     | expr_leaf ',' tag_name
     | expr_leaf 'AND' expr
     | expr_leaf 'OR' expr
     ;

expr_leaf = tag_name | '(' expr ')' | 'NOT' expr ;
```

expr may be empty (just explore basically)
also search recipe titles and ingredients, not just tags

config:
- host
- port
- database
- media folder path (each media has hash)
