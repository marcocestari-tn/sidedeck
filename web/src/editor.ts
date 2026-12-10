import { mount } from 'svelte';
import './app.css';
import './editor/ui/ui.css';
import Editor from './Editor.svelte';

mount(Editor, { target: document.getElementById('app')! });
