import { BrowserRouter, Navigate, Route, Routes } from 'react-router-dom';
import GlobalShell from './layouts/GlobalShell';
import About from './pages/About';
import Install from './pages/Install';

export default function App() {
  return (
    <BrowserRouter>
      <Routes>
        <Route element={<GlobalShell />}>
          <Route path="/" element={<Install />} />
          <Route path="/about" element={<About />} />
          <Route path="*" element={<Navigate to="/" replace />} />
        </Route>
      </Routes>
    </BrowserRouter>
  );
}
