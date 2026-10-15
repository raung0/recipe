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
- /post/id -> post details
- /user/id -> user page, has editable things if id == user_id

user data:
  username/pass, counters (posts, comments etc), role (user/mod/admin)

post data:
  media hash, media opt hash, tags, comments, ratings, media metadata, uploader

tag data:
  name, category (meta tag, general, copyright)


frontend tech:
- tailwind, plain css

frontend:
- logo at top left, on the right login/register/account/logout buttons
- below those things, search bar and filters (centered)
- below those, split in two.
  - left has suggested tags
  - right has grid of results, below grid: pagination

backend shit:
- sqlite
- razor pages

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

config:
- host
- port
- database
- media folder path (each media has hash)

