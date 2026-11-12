(() => {
    const form = document.getElementById("recipe-editor");
    if (!form) return;

    const container = form.querySelector("#recipe-components");
    const payload = form.querySelector("#recipe-draft");
    const status = form.querySelector("#editor-status");
    const undoButton = form.querySelector("#editor-undo");
    const componentLimit = Number(form.dataset.maxComponents);
    const ingredientLimit = Number(form.dataset.maxIngredients);
    const stepLimit = Number(form.dataset.maxSteps);
    const deletions = [];
    let dirty = form.dataset.hasErrors === "true";

    const listRows = (root, selector) => [...root.querySelector(selector).children];
    const components = () => [...container.children];
    const fieldInput = field => field.querySelector(".inline-input");
    const fieldValue = (root, key) => fieldInput(root.querySelector(`[data-field="${key}"]`)).value;
    const cloneTemplate = name => document.getElementById(`${name}-template`).content.firstElementChild.cloneNode(true);

    function announce(message) {
        status.textContent = message;
    }

    function refreshControls() {
        const items = components();
        items.forEach((part, index) => {
            part.querySelector('[data-action="component-up"]').disabled = index === 0;
            part.querySelector('[data-action="component-down"]').disabled = index === items.length - 1;
            part.querySelector('[data-action="remove-component"]').disabled = items.length === 1;
        });
        form.querySelector('[data-action="add-component"]').disabled = items.length >= componentLimit;
        for (const [action, selector, limit, label] of [
            ["add-ingredient", "[data-ingredient]", ingredientLimit, "ingredients"],
            ["add-step", "[data-step]", stepLimit, "instructions"]
        ]) {
            const atLimit = container.querySelectorAll(selector).length >= limit;
            form.querySelectorAll(`[data-action="${action}"]`).forEach(button => {
                button.disabled = atLimit;
                button.title = atLimit ? `Maximum ${limit} ${label} per recipe` : "";
            });
        }
        undoButton.disabled = deletions.length === 0;
        undoButton.hidden = deletions.length === 0;
        form.querySelector(".editor-undo").classList.toggle("has-deletions", deletions.length > 0);
    }

    function closeFieldEditor(field, cancel = false) {
        if (!field.classList.contains("is-editing")) return true;
        const control = fieldInput(field);
        if (cancel) control.value = field.dataset.original;
        else if (!control.checkValidity()) {
            control.reportValidity();
            return false;
        }
        field.querySelector(".inline-value").textContent = control.value || field.dataset.placeholder;
        field.classList.toggle("is-empty", !control.value);
        field.classList.remove("is-editing");
        if (!cancel && control.value !== field.dataset.original) dirty = true;
        refreshControls();
        return true;
    }

    function closeIngredientEditor(item, cancel = false) {
        const controls = [...item.querySelectorAll(".inline-input, [data-optional]")];
        if (cancel) {
            const original = JSON.parse(item.dataset.original);
            controls.forEach((control, index) => {
                if (control.type === "checkbox") control.checked = original[index];
                else control.value = original[index];
            });
        }
        for (const control of controls) {
            if (!control.reportValidity()) return false;
        }
        const text = [fieldValue(item, "Quantity"), fieldValue(item, "Unit"), fieldValue(item, "Name")].filter(Boolean).join(" ")
            + (fieldValue(item, "Note") ? `, ${fieldValue(item, "Note")}` : "")
            + (item.querySelector("[data-optional]").checked ? " (optional)" : "");
        item.querySelector(".ingredient-summary").textContent = text || "New ingredient";
        item.classList.remove("is-editing-ingredient");
        return true;
    }

    function openIngredientEditor(item) {
        for (const field of form.querySelectorAll(".inline-field.is-editing")) {
            if (!closeFieldEditor(field)) return;
        }
        for (const previous of form.querySelectorAll(".is-editing-ingredient")) {
            if (previous === item) return;
            if (!closeIngredientEditor(previous)) return;
        }
        item.dataset.original = JSON.stringify([...item.querySelectorAll(".inline-input, [data-optional]")]
            .map(control => control.type === "checkbox" ? control.checked : control.value));
        item.classList.add("is-editing-ingredient");
        item.querySelector('[data-field="Name"] input').focus();
    }

    function openFieldEditor(field) {
        if (!field || field.classList.contains("is-editing")) return;
        for (const item of form.querySelectorAll(".is-editing-ingredient")) {
            if (!closeIngredientEditor(item)) return;
        }
        for (const previous of form.querySelectorAll(".is-editing")) {
            if (!closeFieldEditor(previous)) return;
        }
        field.dataset.original = fieldInput(field).value;
        field.classList.add("is-editing");
        fieldInput(field).focus();
        if (fieldInput(field).type !== "number") fieldInput(field).select();
    }

    function appendItem(parent, template, key) {
        const item = cloneTemplate(template);
        parent.append(item);
        dirty = true;
        refreshControls();
        if (template === "ingredient") openIngredientEditor(item);
        else openFieldEditor(item.querySelector(`[data-field="${key}"]`));
        return item;
    }

    function removeItem(item) {
        const parent = item.parentElement;
        deletions.push({ item, parent, next: item.nextSibling });
        item.remove();
        dirty = true;
        refreshControls();
        undoButton.focus();
        announce("Deleted. Use undo deletion to restore it.");
    }

    function moveComponent(component, direction) {
        const sibling = direction === "up" ? component.previousElementSibling : component.nextElementSibling;
        if (!sibling) return;
        if (direction === "up") sibling.before(component);
        else sibling.after(component);
        dirty = true;
        refreshControls();
        component.querySelector('[data-action="edit"]').focus();
    }

    function undoDeletion() {
        const deletion = deletions.at(-1);
        if (!deletion || (!container.contains(deletion.parent) && deletion.parent !== container)) {
            announce("Restore the deleted parent component first.");
            return;
        }
        if (deletion.item.matches("[data-recipe-component]") && components().length >= componentLimit) {
            announce(`Remove a component before restoring this one; the limit is ${componentLimit}.`);
            return;
        }
        if (deletion.item.matches("[data-recipe-component]") &&
            (container.querySelectorAll("[data-ingredient]").length + deletion.item.querySelectorAll("[data-ingredient]").length > ingredientLimit ||
             container.querySelectorAll("[data-step]").length + deletion.item.querySelectorAll("[data-step]").length > stepLimit)) {
            announce("Remove ingredients or instructions before restoring this component; the recipe limits would be exceeded.");
            return;
        }
        if (deletion.item.matches("[data-ingredient]") && container.querySelectorAll("[data-ingredient]").length >= ingredientLimit) {
            announce(`Remove an ingredient before restoring this one; the limit is ${ingredientLimit}.`);
            return;
        }
        if (deletion.item.matches("[data-step]") && container.querySelectorAll("[data-step]").length >= stepLimit) {
            announce(`Remove an instruction before restoring this one; the limit is ${stepLimit}.`);
            return;
        }
        deletions.pop();
        const next = deletion.next?.parentNode === deletion.parent ? deletion.next : null;
        deletion.parent.insertBefore(deletion.item, next);
        dirty = true;
        refreshControls();
        const focusTarget = [...deletion.item.querySelectorAll("button")]
            .find(button => !button.disabled && button.getClientRects().length);
        focusTarget?.focus();
        announce("Deletion undone.");
    }

    function serializeDraft() {
        const draft = {};
        for (const key of ["Title", "Yield", "Prep", "Cook", "Total", "Notes", "Sources", "Tags"]) {
            draft[key] = fieldValue(form, key);
        }
        draft.Components = components().map(part => ({
            Name: fieldValue(part, "Name"),
            Ingredients: listRows(part, ".ingredient-list").map(ingredient => ({
                Name: fieldValue(ingredient, "Name"),
                Quantity: fieldValue(ingredient, "Quantity"),
                Unit: fieldValue(ingredient, "Unit"),
                Note: fieldValue(ingredient, "Note"),
                Optional: ingredient.querySelector("[data-optional]").checked
            })),
            Steps: listRows(part, ".instruction-list").map(step => fieldValue(step, "Text"))
        }));
        return draft;
    }

    form.addEventListener("dblclick", event => {
        if (event.target.closest(".inline-value")) openFieldEditor(event.target.closest(".inline-field"));
        else if (event.target.closest(".ingredient-summary")) openIngredientEditor(event.target.closest("[data-ingredient]"));
    });

    form.addEventListener("keydown", event => {
        const ingredient = event.target.closest("[data-ingredient]");
        if (ingredient && event.target.matches(".ingredient-summary") && ["Enter", " "].includes(event.key)) {
            event.preventDefault();
            openIngredientEditor(ingredient);
            return;
        }
        if (ingredient?.classList.contains("is-editing-ingredient") &&
            (event.key === "Escape" || event.key === "Enter" && event.target.matches("input"))) {
            event.preventDefault();
            if (closeIngredientEditor(ingredient, event.key === "Escape")) ingredient.querySelector('[data-action="edit-ingredient"]').focus();
            return;
        }
        const field = event.target.closest(".inline-field");
        if (!field) return;
        if (event.target.matches(".inline-value") && ["Enter", " "].includes(event.key)) {
            event.preventDefault();
            openFieldEditor(field);
        } else if (event.key === "Escape" && field.classList.contains("is-editing")) {
            event.preventDefault();
            closeFieldEditor(field, true);
            field.querySelector('[data-action="edit"]').focus();
        } else if (event.key === "Enter" && event.target.matches(".inline-input") &&
                   (event.target.tagName !== "TEXTAREA" || event.ctrlKey || event.metaKey)) {
            event.preventDefault();
            if (closeFieldEditor(field)) field.querySelector('[data-action="edit"]').focus();
        }
    });

    form.addEventListener("click", event => {
        const button = event.target.closest("button[data-action]");
        if (!button || button.disabled) return;
        const field = button.closest(".inline-field");
        const part = button.closest("[data-recipe-component]");
        const action = button.dataset.action;
        switch (action) {
            case "edit":
                openFieldEditor(field);
                break;
            case "edit-ingredient":
                openIngredientEditor(button.closest("[data-ingredient]"));
                break;
            case "accept-ingredient":
            case "cancel-ingredient": {
                const item = button.closest("[data-ingredient]");
                if (closeIngredientEditor(item, action === "cancel-ingredient")) {
                    item.querySelector('[data-action="edit-ingredient"]').focus();
                }
                break;
            }
            case "accept":
            case "cancel":
                if (closeFieldEditor(field, action === "cancel")) field.querySelector('[data-action="edit"]').focus();
                break;
            case "add-component":
                if (components().length < componentLimit) {
                    appendItem(container, "component", "Name");
                    announce("Component added.");
                }
                break;
            case "add-ingredient":
                appendItem(part.querySelector(".ingredient-list"), "ingredient", "Name");
                announce("Ingredient added.");
                break;
            case "add-step":
                appendItem(part.querySelector(".instruction-list"), "step", "Text");
                announce("Instruction added.");
                break;
            case "remove-component":
                if (components().length > 1) removeItem(part);
                break;
            case "remove-ingredient":
                removeItem(button.closest("[data-ingredient]"));
                break;
            case "remove-step":
                removeItem(button.closest("[data-step]"));
                break;
            case "component-up":
                moveComponent(part, "up");
                break;
            case "component-down":
                moveComponent(part, "down");
                break;
            case "undo":
                undoDeletion();
                break;
        }
    });

    form.addEventListener("input", () => { dirty = true; });
    form.addEventListener("change", () => { dirty = true; });
    form.addEventListener("submit", event => {
        for (const item of form.querySelectorAll(".is-editing-ingredient")) {
            if (!closeIngredientEditor(item)) {
                event.preventDefault();
                return;
            }
        }
        for (const field of form.querySelectorAll(".inline-field")) {
            if (!fieldInput(field).checkValidity()) {
                event.preventDefault();
                openFieldEditor(field);
                fieldInput(field).reportValidity();
                return;
            }
            closeFieldEditor(field);
        }
        const summary = form.querySelector('[name="summary"]');
        if (summary && !summary.reportValidity()) {
            event.preventDefault();
            return;
        }
        payload.value = JSON.stringify(serializeDraft());
        dirty = false;
    });

    window.addEventListener("beforeunload", event => {
        if (dirty) {
            event.preventDefault();
            event.returnValue = "";
        }
    });

    form.querySelectorAll(".inline-field").forEach(field => {
        field.classList.toggle("is-empty", !fieldInput(field).value);
    });
    form.noValidate = true;
    form.classList.add("editor-ready");
    refreshControls();
})();
