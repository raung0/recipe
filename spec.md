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
- /user/id -> user page, has editable things if id == user_id

user data:
  username/pass, counters (posts, comments etc), role (user/mod/admin)

recipe data:
  title, servings/yield, prep/cook/total time (optional), ordered components,
  notes (optional), sources/attribution, tags, comments, ratings, creator, timestamps,
  parent recipe (optional), variant explanation (if variant), tabular notation (optional)

component data:
  name (optional for a single-component recipe), ordered ingredients, ordered steps
- components keep each preparation's ingredients and instructions together (e.g. crust, filling, assembly)
- each component requires instructions; assembly/finishing components may have no ingredients
- the complete recipe still requires ingredients; simple recipes use one unnamed component
- a recipe can have up to 50 ingredients and 30 instructions across all components
- components can be added, reordered, and removed while drafting
- at least one tag is required per recipe

recipe editor:
- new and edit use the same editor and layout as the published recipe
- double-click text to edit; pencil buttons provide touch/keyboard access
- add components, ingredients, and individual instructions with buttons
- ingredient editing has separate name, quantity, unit, preparation note, and optional fields
- delete icons use Lucide; deletions can be undone before saving
- Enter confirms short fields; Escape cancels; instruction text supports line breaks and Ctrl/Cmd+Enter to confirm
- instructions support *italics* or _italics_, **bold**, and ***underline*** or __underline__; HTML is displayed as text
- changes stay in the draft until publishing/saving; warn before leaving with unsaved changes
- edits require a summary and base revision; stale submissions retain their draft and cannot overwrite newer revisions
- inline editing requires JavaScript; published recipes remain readable without it

ingredient data:
  name, quantity (optional), unit (optional), preparation note, optional ingredient flag
  quantities can be fractions, ranges, "to taste" etc

wiki shit:
- anyone can browse, registered users can submit/edit recipes and tags, contribute images
- recipes aren't owned by whoever submitted them
- revisions store content, editor, timestamp, edit summary, base revision
- content includes ordered components with their ingredients/steps, tags, variant links and tabular notation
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
  recipe, photo, dimensions, uploader, timestamp
- images are optional, and editors add or remove them in the recipe editor before saving
- show the first uploaded photo below the recipe title and the rest in a square thumbnail grid at the bottom; photos open in the same tab
- photos have no descriptions or captions
- select a cover for browse results, log who changed it
- images belong to the specific recipe/variant, can be reported separately

tabular recipe notation:
- optional, inspired by cookingforengineers.com
- ingredients and numbered steps still required, grouped by component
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
- recipe page has components in order, each with its ingredients/instructions, gallery/notes/attribution below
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
