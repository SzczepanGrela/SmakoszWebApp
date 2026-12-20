history.scrollRestoration = 'manual';

document.addEventListener('DOMContentLoaded', function () {
    document.getElementById('app-reload').addEventListener('click', function () {
        location.reload();
    });
});

fetch('appsettings.json')
    .then(function (response) { return response.ok ? response.json() : {}; })
    .then(function (config) { window.__smakoszApiUrl = config.ApiBaseUrl || ''; })
    .catch(function () {});
