interface NodeFs {
  readFileSync(path: string, encoding: 'utf8'): string;
}

declare const process: { getBuiltinModule(name: 'node:fs'): NodeFs };

const globalStyles = document.createElement('style');
globalStyles.textContent = process.getBuiltinModule('node:fs').readFileSync('src/styles.css', 'utf8');
document.head.appendChild(globalStyles);