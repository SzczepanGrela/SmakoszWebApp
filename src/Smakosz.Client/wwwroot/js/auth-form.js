window.smakoszAuthForm = {
    read: function (formId, names) {
        const fields = new FormData(document.getElementById(formId));
        return Object.fromEntries(names.map(name => [name, fields.get(name) ?? '']));
    }
};
