/*
    Shared client-side helpers for TightWiki pages.
    Localized labels are provided by the layout in window.twText.
*/
(function () {
    const text = Object.assign({ confirmTitle: 'Are you sure?', yes: 'Yes', no: 'No', close: 'Close' }, window.twText || {});

    /**
     * Shows a Bootstrap confirmation dialog, resolving to true if the user chose "Yes".
     * The message is always displayed as text.
     */
    window.twConfirm = function (message) {
        return new Promise(function (resolve) {
            const modalElement = document.createElement('div');
            modalElement.className = 'modal fade';
            modalElement.tabIndex = -1;
            modalElement.setAttribute('aria-hidden', 'true');
            modalElement.innerHTML =
                '<div class="modal-dialog modal-dialog-centered"><div class="modal-content">' +
                '<div class="modal-header"><h5 class="modal-title"></h5><button type="button" class="btn-close" data-bs-dismiss="modal"></button></div>' +
                '<div class="modal-body tw-message"></div>' +
                '<div class="modal-footer"><button type="button" class="btn btn-secondary" data-bs-dismiss="modal"></button>' +
                '<button type="button" class="btn btn-danger"></button></div>' +
                '</div></div>';

            modalElement.querySelector('.modal-title').textContent = text.confirmTitle;
            modalElement.querySelector('.modal-body').textContent = message;
            modalElement.querySelector('.btn-close').setAttribute('aria-label', text.close);
            const [noButton, yesButton] = modalElement.querySelectorAll('.modal-footer .btn');
            noButton.textContent = text.no;
            yesButton.textContent = text.yes;

            document.body.appendChild(modalElement);
            const modal = new bootstrap.Modal(modalElement);
            let confirmed = false;

            yesButton.addEventListener('click', function () {
                confirmed = true;
                modal.hide();
            });
            //These confirm destructive actions, so the safe choice has the focus.
            modalElement.addEventListener('shown.bs.modal', function () {
                noButton.focus();
            });
            modalElement.addEventListener('hidden.bs.modal', function () {
                modal.dispose();
                modalElement.remove();
                resolve(confirmed);
            });

            modal.show();
        });
    };

    //Links with a data-tw-confirm="message" attribute only navigate after the user confirms.
    document.addEventListener('click', function (event) {
        const link = event.target.closest('a[data-tw-confirm]');
        if (!link) {
            return;
        }
        event.preventDefault();
        window.twConfirm(link.getAttribute('data-tw-confirm')).then(function (confirmed) {
            if (confirmed) {
                window.location.href = link.href;
            }
        });
    });

    //Images of a ##AttachmentGallery open in a viewer that can step through the gallery.
    //  Without this (or with a modifier key held) their links open the image as usual.
    document.addEventListener('click', function (event) {
        const link = event.target.closest('.tw-gallery a');
        if (!link || event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || typeof HTMLDialogElement !== 'function') {
            return;
        }
        event.preventDefault();

        const links = Array.from(link.closest('.tw-gallery').querySelectorAll('a'));
        let index = links.indexOf(link);

        const dialog = document.createElement('dialog');
        dialog.className = 'tw-lightbox';
        dialog.innerHTML = '<button type="button" class="tw-lightbox-close"><i class="bi bi-x-lg"></i></button>'
            + '<button type="button" class="tw-lightbox-previous"><i class="bi bi-chevron-left"></i></button>'
            + '<figure><img alt=""><figcaption></figcaption></figure>'
            + '<button type="button" class="tw-lightbox-next"><i class="bi bi-chevron-right"></i></button>';

        const image = dialog.querySelector('img');
        const caption = dialog.querySelector('figcaption');

        function show(newIndex) {
            index = (newIndex + links.length) % links.length;
            image.src = links[index].href;
            image.alt = caption.textContent = links[index].title;
        }

        dialog.querySelectorAll('.tw-lightbox-previous, .tw-lightbox-next').forEach(function (button) {
            button.hidden = links.length < 2;
        });
        dialog.querySelector('.tw-lightbox-previous').addEventListener('click', function () { show(index - 1); });
        dialog.querySelector('.tw-lightbox-next').addEventListener('click', function () { show(index + 1); });
        dialog.querySelector('.tw-lightbox-close').addEventListener('click', function () { dialog.close(); });
        dialog.addEventListener('click', function (e) { if (e.target === dialog) { dialog.close(); } });
        dialog.addEventListener('keydown', function (e) {
            if (e.key === 'ArrowLeft') { show(index - 1); }
            if (e.key === 'ArrowRight') { show(index + 1); }
        });
        dialog.addEventListener('close', function () { dialog.remove(); });

        show(index);
        document.body.appendChild(dialog);
        dialog.showModal();
    });

    //The divider of a {{Compare}} follows its slider.
    document.addEventListener('input', function (event) {
        const compare = event.target.closest('.tw-compare');
        if (compare) {
            compare.style.setProperty('--tw-compare', event.target.value + '%');
        }
    });

    //{{Tabs}} get a button for each of their tabs, and show one tab at a time.
    document.addEventListener('DOMContentLoaded', function () {
        document.querySelectorAll('.tw-tabs').forEach(function (container) {
            const tabs = Array.from(container.querySelectorAll(':scope > .tw-tab'));
            if (tabs.length === 0) {
                return;
            }

            const list = document.createElement('ul');
            list.className = 'nav nav-tabs';

            function select(selected) {
                tabs.forEach(function (tab, index) {
                    tab.hidden = index !== selected;
                    list.children[index].firstChild.classList.toggle('active', index === selected);
                    list.children[index].firstChild.setAttribute('aria-pressed', index === selected);
                });
            }

            tabs.forEach(function (tab, index) {
                const item = document.createElement('li');
                item.className = 'nav-item';
                const button = document.createElement('button');
                button.type = 'button';
                button.className = 'nav-link';
                button.textContent = tab.dataset.title;
                button.addEventListener('click', function () { select(index); });
                item.appendChild(button);
                list.appendChild(item);
            });

            container.prepend(list);
            container.classList.add('tw-ready');
            select(0);
        });
    });

    //Success messages dismiss themselves after a few seconds.
    document.addEventListener('DOMContentLoaded', function () {
        setTimeout(function () {
            document.querySelectorAll('.auto-dismiss-alert').forEach(function (alertElement) {
                alertElement.classList.remove('show');
                setTimeout(function () { alertElement.remove(); }, 300);
            });
        }, 5000);
    });
})();
