(() => {
    const form = document.getElementById("recipe-editor");
    if (!form) return;

    const container = form.querySelector("#recipe-components");
    const payload = form.querySelector("#recipe-draft");
    const componentLimit = Number(form.dataset.maxComponents);
    const ingredientLimit = Number(form.dataset.maxIngredients);
    const stepLimit = Number(form.dataset.maxSteps);
    let dirty = form.dataset.hasErrors === "true";

    const listRows = (root, selector) => [...root.querySelector(selector).children];
    const components = () => [...container.children];
    const fieldInput = field => field.querySelector(".inline-input");
    const fieldValue = (root, key) => fieldInput(root.querySelector(`[data-field="${key}"]`)).value;
    const cloneTemplate = name => document.getElementById(`${name}-template`).content.firstElementChild.cloneNode(true);

    const picker = form.querySelector("#dish-photo");
    const addPhoto = form.querySelector("#add-photo");
    const removedPhotos = form.elements.namedItem("removedPhotos");
    const pendingPhotos = new Map();
    const maxPhotoUploads = Number(form.dataset.maxPhotoUploads);
    const maxPhotoBytes = Number(form.dataset.maxPhotoBytes);
    const photoRejections = form.querySelector("#photo-rejections");
    const saveErrors = document.getElementById("recipe-save-errors");
    let saving = false;

    function showMessages(list, messages) {
        list.replaceChildren(...messages.map(message => {
            const item = document.createElement("li");
            item.textContent = message;
            return item;
        }));
    }

    addPhoto.addEventListener("click", () => picker.click());
    picker.addEventListener("change", () => {
        let added = false;
        const rejected = [];
        for (const file of picker.files) {
            let reason;
            if (file.size === 0) reason = "The file is empty.";
            else if (file.size > maxPhotoBytes) reason = "The file is over 10 MB.";
            else if (file.type && !["image/jpeg", "image/png", "image/webp"].includes(file.type)) {
                reason = "Choose a JPEG, PNG, or WebP file.";
            } else if (pendingPhotos.size >= maxPhotoUploads) {
                reason = `You can add up to ${maxPhotoUploads} photos per save.`;
            }
            if (reason) {
                rejected.push(`${file.name}: ${reason}`);
                continue;
            }

            const tile = cloneTemplate("photo");
            const url = URL.createObjectURL(file);
            tile.querySelector("img").src = url;
            tile.querySelector("button").setAttribute("aria-label", `Remove ${file.name}`);
            addPhoto.closest("li").before(tile);
            pendingPhotos.set(tile, { file, url });
            added = true;
            dirty = true;
        }
        picker.value = "";
        showMessages(photoRejections, rejected);
        if (added) addPhoto.scrollIntoView({ block: "nearest", inline: "nearest" });
    });

    form.querySelector(".photo-strip").addEventListener("click", event => {
        const button = event.target.closest(".photo-remove");
        if (!button) return;
        const tile = button.closest("li");
        const focusTarget = tile.nextElementSibling?.querySelector("button") ?? addPhoto;
        const pending = pendingPhotos.get(tile);
        if (pending) {
            URL.revokeObjectURL(pending.url);
            pendingPhotos.delete(tile);
        } else {
            removedPhotos.value = [removedPhotos.value, tile.dataset.photoId].filter(Boolean).join(",");
        }
        tile.remove();
        focusTarget.focus();
        dirty = true;
    });

    form.addEventListener("formdata", event => {
        for (const { file } of pendingPhotos.values()) event.formData.append("photos", file);
    });

    async function saveWithPhotos() {
        saving = true;
        form.inert = true;
        form.setAttribute("aria-busy", "true");
        saveErrors.hidden = true;
        let errors;
        try {
            const response = await fetch(form.action, {
                method: "POST",
                headers: { Accept: "application/json" },
                body: new FormData(form)
            });
            const type = response.headers.get("Content-Type") ?? "";
            if (response.redirected) {
                errors = ["Your session may have expired. Sign in in another tab, then try again."];
            } else if (type.startsWith("application/json")) {
                const result = await response.json();
                if (response.ok && result.location) {
                    dirty = false;
                    window.location.assign(result.location);
                    return;
                }
                errors = result.errors;
            } else if (!response.ok && type.startsWith("text/plain")) {
                errors = [await response.text()];
            }
        } catch {
            errors = ["Could not confirm the save. Check your connection before trying again."];
        } finally {
            saving = false;
            form.inert = false;
            form.removeAttribute("aria-busy");
        }

        showMessages(saveErrors.querySelector("ul"), errors ?? ["The server could not save this recipe."]);
        saveErrors.hidden = false;
        saveErrors.focus();
    }

    function makeInstructionListsSortable(root) {
        root.querySelectorAll(".instruction-list").forEach(list => {
            Sortable.create(list, {
                group: "recipe-instructions",
                handle: ".instruction-drag-handle",
                draggable: "[data-step]",
                ghostClass: "instruction-placeholder",
                emptyInsertThreshold: 30,
                onStart: () => form.classList.add("dragging-instruction"),
                onEnd: event => {
                    form.classList.remove("dragging-instruction");
                    if (event.from !== event.to || event.oldIndex !== event.newIndex) dirty = true;
                    event.item.querySelector(".instruction-drag-handle").focus();
                }
            });
        });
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
            ["add-step", "[data-step]", stepLimit, "instructions"],
            ["add-before-step", "[data-step]", stepLimit, "instructions"],
            ["add-after-step", "[data-step]", stepLimit, "instructions"]
        ]) {
            const atLimit = form.querySelectorAll(selector).length >= limit;
            form.querySelectorAll(`[data-action="${action}"]`).forEach(button => {
                button.disabled = atLimit;
                button.title = atLimit ? `Maximum ${limit} ${label} per recipe` : "";
            });
        }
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
        if (template === "component") makeInstructionListsSortable(item);
        dirty = true;
        refreshControls();
        if (template === "ingredient") openIngredientEditor(item);
        else openFieldEditor(item.querySelector(`[data-field="${key}"]`));
        return item;
    }

    function removeItem(item) {
        const focusTarget = item.nextElementSibling?.querySelector("button") || item.previousElementSibling?.querySelector("button");
        item.querySelectorAll(".instruction-list").forEach(list => Sortable.get(list)?.destroy());
        item.remove();
        dirty = true;
        refreshControls();
        focusTarget?.focus();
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

    function moveStep(step, direction, focusSelector) {
        const lists = [...form.querySelectorAll(".instruction-list")];
        const list = step.parentElement;
        const sibling = direction === "up" ? step.previousElementSibling : step.nextElementSibling;
        if (sibling) {
            if (direction === "up") sibling.before(step);
            else sibling.after(step);
        } else {
            const index = lists.indexOf(list) + (direction === "up" ? -1 : 1);
            const target = lists[index];
            if (!target) return;
            if (direction === "up") target.append(step);
            else target.prepend(step);
        }
        dirty = true;
        step.querySelector(focusSelector).focus();
    }

    function serializeDraft() {
        const draft = {};
        for (const key of ["Title", "Yield", "Prep", "Cook", "Total", "Notes", "Sources", "Tags"]) {
            draft[key] = fieldValue(form, key);
        }
        draft.Components = components().map(part => ({
            Name: fieldValue(part, "Name"),
            BeforeInstructions: listRows(part, ".before-instruction-list").map(step => fieldValue(step, "Text")),
            Ingredients: listRows(part, ".ingredient-list").map(ingredient => ({
                Name: fieldValue(ingredient, "Name"),
                Quantity: fieldValue(ingredient, "Quantity"),
                Unit: fieldValue(ingredient, "Unit"),
                Note: fieldValue(ingredient, "Note"),
                Optional: ingredient.querySelector("[data-optional]").checked
            })),
            Steps: listRows(part, ".component-instructions .instruction-list").map(step => fieldValue(step, "Text"))
        }));
        draft.AfterInstructions = listRows(form, "#after-instruction-list").map(step => fieldValue(step, "Text"));
        return draft;
    }

    form.addEventListener("dblclick", event => {
        if (event.target.closest(".inline-value")) openFieldEditor(event.target.closest(".inline-field"));
        else if (event.target.closest(".ingredient-summary")) openIngredientEditor(event.target.closest("[data-ingredient]"));
    });

    form.addEventListener("keydown", event => {
        if (event.target.matches(".instruction-drag-handle") && ["ArrowUp", "ArrowDown"].includes(event.key)) {
            event.preventDefault();
            moveStep(event.target.closest("[data-step]"), event.key === "ArrowUp" ? "up" : "down", ".instruction-drag-handle");
            return;
        }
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
                }
                break;
            case "add-ingredient":
                appendItem(part.querySelector(".ingredient-list"), "ingredient", "Name");
                break;
            case "add-step":
                appendItem(part.querySelector(".component-instructions .instruction-list"), "step", "Text");
                break;
            case "add-before-step":
                appendItem(part.querySelector(".before-instruction-list"), "step", "Text");
                break;
            case "add-after-step":
                appendItem(form.querySelector("#after-instruction-list"), "step", "Text");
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
            case "step-up":
            case "step-down":
                moveStep(button.closest("[data-step]"), action === "step-up" ? "up" : "down", `[data-action="${action}"]`);
                break;
            case "component-up":
                moveComponent(part, "up");
                break;
            case "component-down":
                moveComponent(part, "down");
                break;
        }
    });

    form.addEventListener("input", () => { dirty = true; });
    form.addEventListener("change", event => { if (event.target !== picker) dirty = true; });
    form.addEventListener("submit", event => {
        if (saving) {
            event.preventDefault();
            return;
        }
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
        if (pendingPhotos.size > 0) {
            event.preventDefault();
            void saveWithPhotos();
            return;
        }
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
    makeInstructionListsSortable(form);
    form.noValidate = true;
    form.classList.add("editor-ready");
    refreshControls();
})();
