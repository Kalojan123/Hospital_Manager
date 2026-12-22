const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');
const assert = require('node:assert/strict');
const test = require('node:test');

const script = fs.readFileSync(path.join(__dirname, '../Hospital_Manager/wwwroot/js/Register.js'), 'utf8');

for (const initialRole of ['', 'Patient', 'Doctor']) {
    test(`Doctor fields initialize and toggle for role '${initialRole}'`, () => {
        const role = { value: initialRole, addEventListener(type, callback) { this.change = callback; } };
        const fields = { style: {} };
        vm.runInNewContext(script, {
            document: {
                getElementById(id) {
                    return { roleSelect: role, doctorFields: fields }[id];
                }
            }
        });
        assert.equal(fields.style.display, initialRole === 'Doctor' ? 'block' : 'none');
        role.value = 'Doctor';
        role.change();
        assert.equal(fields.style.display, 'block');
        role.value = 'Patient';
        role.change();
        assert.equal(fields.style.display, 'none');
    });
}
