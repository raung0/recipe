namespace Application

open Giraffe.ViewEngine

module RecipeView =
    let private instructionText (text: string) =
        let nodes = ResizeArray<XmlNode>()
        let mutable position = 0
        let mutable cursor = 0

        let delimiterLength start character =
            let mutable finish = start

            while finish < text.Length && text[finish] = character do
                finish <- finish + 1

            finish - start

        while cursor < text.Length do
            let character = text[cursor]

            if character <> '*' && character <> '_' then
                cursor <- cursor + 1
            else
                let count = delimiterLength cursor character
                let valid = if character = '*' then count <= 3 else count <= 2
                let contentStart = cursor + count
                let mutable finish = contentStart

                if valid then
                    while finish < text.Length
                          && text[finish] <> character
                          && text[finish] <> '\n'
                          && text[finish] <> '\r' do
                        finish <- finish + 1

                if
                    valid
                    && finish > contentStart
                    && finish < text.Length
                    && text[finish] = character
                    && delimiterLength finish character = count
                then
                    nodes.Add(str (text.Substring(position, cursor - position)))
                    let content = str (text.Substring(contentStart, finish - contentStart))

                    if character = '*' && count = 3 || character = '_' && count = 2 then
                        nodes.Add(u [] [ content ])
                    elif character = '*' && count = 2 then
                        nodes.Add(strong [] [ content ])
                    else
                        nodes.Add(em [] [ content ])

                    cursor <- finish + count
                    position <- cursor
                else
                    cursor <- contentStart

        nodes.Add(str (text.Substring position))
        List.ofSeq nodes

    let icon name =
        img [ _src $"/icons/lucide/{name}.svg"; _alt ""; _class "icon" ]

    let action operation iconName caption =
        button [
            _type "button"
            _class "editor-control"
            attr "data-action" operation
            attr "aria-label" caption
            _title caption
        ] [ icon iconName ]

    let add operation caption =
        button [
            _type "button"
            _class "editor-add editor-control"
            attr "data-action" operation
        ] [ icon "plus"; str caption ]

    let private fieldWithActions editing key caption value placeholder multiline numeric limit extraActions =
        if not editing then
            str value
        else
            span [
                _class "inline-field"
                attr "data-field" key
                attr "data-placeholder" placeholder
            ] [
                span [
                    _class "inline-value"
                    _tabindex "0"
                    attr "role" "button"
                    attr "aria-label" $"Edit {caption}"
                ] [ str (if value = "" then placeholder else value) ]
                action "edit" "pencil" $"Edit {caption}"
                yield! extraActions
                span [ _class "inline-input-wrap" ] [
                    if multiline then
                        textarea [
                            _class "inline-input"
                            attr "aria-label" caption
                            _rows "3"
                            _maxlength (string limit)
                        ] [ str value ]
                    else
                        input (
                            [ _class "inline-input"
                              attr "aria-label" caption
                              _value value
                              _maxlength (string limit)
                              _type (if numeric then "number" else "text") ]
                            @ if numeric then
                                  [ _min "0"; _max "525600"; _step "1" ]
                              else
                                  []
                        )
                ]
                span [ _class "inline-edit-controls" ] [
                    action "accept" "check" $"Confirm {caption}"
                    action "cancel" "x" $"Cancel editing {caption}"
                ]
            ]

    let private field editing key caption value placeholder multiline numeric limit =
        fieldWithActions editing key caption value placeholder multiline numeric limit []

    let private formatMinutes (value: string) =
        match System.Int32.TryParse value with
        | true, minutes ->
            let hours, remainder = minutes / 60, minutes % 60
            let hourLabel = if hours = 1 then "hour" else "hours"
            let minuteLabel = if remainder = 1 then "minute" else "minutes"

            [ if hours > 0 then
                  yield $"{hours} {hourLabel}"
              if remainder > 0 || hours = 0 then
                  yield $"{remainder} {minuteLabel}" ]
            |> String.concat " "
        | _ -> value

    let ingredient editing (item: Ingredient) =
        let text =
            String.concat " " ([ item.Quantity; item.Unit; item.Name ] |> List.filter ((<>) ""))
            + (if item.Note = "" then "" else ", " + item.Note)
            + if item.Optional then " (optional)" else ""

        li [ attr "data-ingredient" "" ] [
            span
                ([ _class "ingredient-summary" ]
                 @ if editing then
                       [ _tabindex "0"; attr "role" "button"; attr "aria-label" "Edit ingredient" ]
                   else
                       [])
                [ str (if editing && text = "" then "New ingredient" else text) ]
            if editing then
                action "edit-ingredient" "pencil" "Edit ingredient"
                action "remove-ingredient" "trash-2" "Delete ingredient"

                div [ _class "ingredient-fields" ] [
                    for key, caption, value in
                        [ "Name", "Ingredient", item.Name
                          "Quantity", "Quantity", item.Quantity
                          "Unit", "Unit", item.Unit
                          "Note", "Preparation note", item.Note ] do
                        span [ attr "data-field" key ] [
                            label [] [ str caption; input [ _class "inline-input"; _value value; _maxlength "500" ] ]
                        ]
                    label [ _class "optional-ingredient" ] [
                        input (
                            [ _type "checkbox"; attr "data-optional" "" ]
                            @ if item.Optional then [ _checked ] else []
                        )
                        str "optional"
                    ]
                    action "accept-ingredient" "check" "Confirm ingredient"
                    action "cancel-ingredient" "x" "Cancel editing ingredient"
                ]
        ]

    let step editing text =
        li [ attr "data-step" "" ] [
            if editing then
                button [
                    _type "button"
                    _class "instruction-drag-handle editor-control"
                    attr "aria-label" "Move instruction; use arrow keys or drag"
                    _title "Drag to move instruction, or use arrow keys"
                ] [ str "⋮⋮" ]

                fieldWithActions true "Text" "instruction" text "Write an instruction" true false 20000 [
                    action "step-up" "arrow-up" "Move instruction up"
                    action "step-down" "arrow-down" "Move instruction down"
                    action "remove-step" "trash-2" "Delete instruction"
                ]
            else
                yield! instructionText text
        ]

    let part editing (item: RecipeComponent) =
        let subsection = if not editing && item.Name = "" then h3 else h4

        section [ _class "recipe-component"; attr "data-recipe-component" "" ] [
            if editing || item.BeforeInstructions.Length > 0 then
                section [ _class "boundary-instructions" ] [
                    ol [ _class "instruction-list before-instruction-list" ] [
                        for text in item.BeforeInstructions do
                            step editing text
                    ]
                    if editing then
                        add "add-before-step" "add instruction"
                ]
            if editing || item.Name <> "" then
                h3 [ _class "component-heading" ] [
                    field editing "Name" "component name" item.Name "Component name" false false 200
                    if editing then
                        span [ _class "component-actions" ] [
                            action "component-up" "arrow-up" "Move component up"
                            action "component-down" "arrow-down" "Move component down"
                            action "remove-component" "trash-2" "Delete component"
                        ]
                ]
            div [
                _class (
                    if not editing && item.Ingredients.Length = 0 then
                        "recipe-body instructions-only"
                    else
                        "recipe-body"
                )
            ] [
                if
                    editing
                    || item.Ingredients
                       |> Array.exists (fun (ingredient: Ingredient) ->
                           ingredient.Name <> ""
                           || ingredient.Quantity <> ""
                           || ingredient.Unit <> ""
                           || ingredient.Note <> "")
                then
                    div [ _class "component-ingredients" ] [
                        subsection [] [ str "Ingredients" ]
                        ul [ _class "ingredient-list" ] [
                            for ingredientItem in item.Ingredients do
                                ingredient editing ingredientItem
                        ]
                        if editing then
                            add "add-ingredient" "add ingredient"
                    ]
                if editing || item.Steps |> Array.exists (fun (text: string) -> text.Trim() <> "") then
                    div [ _class "component-instructions" ] [
                        subsection [] [ str "Instructions" ]
                        ol [ _class "instruction-list" ] [
                            for text in item.Steps do
                                step editing text
                        ]
                        if editing then
                            add "add-step" "add instruction"
                    ]
            ]
        ]

    let render editing (form: RecipeForm) (preview: XmlNode option) =
        article [ _class "recipe-content" ] [
            h2 [] [
                field editing "Title" "recipe title" form.Title "Recipe title" false false 200
            ]
            yield! Option.toList preview
            dl [ _class "recipe-times" ] [
                for key, caption, value, numeric in
                    [ "Yield", "Servings / yield", form.Yield, false
                      "Prep", "Prep", form.Prep, true
                      "Cook", "Cook", form.Cook, true
                      "Total", "Total", form.Total, true ] do
                    if editing || value <> "" then
                        dt [] [ str caption ]

                        dd [] [
                            field
                                editing
                                key
                                caption
                                (if numeric && not editing then
                                     formatMinutes value
                                 else
                                     value)
                                (if numeric then "minutes (optional)" else "yield (optional)")
                                false
                                numeric
                                200
                        ]
            ]
            div [ _id "recipe-components" ] [
                for item in form.Components do
                    part editing item
            ]
            if editing then
                add "add-component" "add component"
            if editing || form.AfterInstructions.Length > 0 then
                section [ _class "boundary-instructions" ] [
                    ol [ _id "after-instruction-list"; _class "instruction-list" ] [
                        for text in form.AfterInstructions do
                            step editing text
                    ]
                    if editing then
                        add "add-after-step" "add instruction"
                ]
            for key, caption, value, limit in
                [ "Notes", "Notes", form.Notes, 10000
                  "Sources", "Sources / attribution", form.Sources, 4000 ] do
                if editing || value <> "" then
                    section [] [
                        h3 [] [ str caption ]
                        p [ _class "plain-text" ] [
                            field
                                editing
                                key
                                caption
                                value
                                $"Add {caption.ToLowerInvariant()} (optional)"
                                true
                                false
                                limit
                        ]
                    ]
            if editing then
                p [] [
                    str "Tags: "
                    field true "Tags" "tags" form.Tags "comma-separated tags (required)" false false 2000
                ]
            else
                ul [ _class "tags"; attr "aria-label" "Tags" ] [
                    for tag in form.Tags.Split ',' |> Array.map _.Trim() |> Array.filter ((<>) "") do
                        li [] [ str tag ]
                ]
        ]
