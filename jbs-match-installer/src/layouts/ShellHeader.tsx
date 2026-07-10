export function ShellHeader() {
  return (
    <header
      className="flex-none relative px-6 py-4 border-b border-[rgba(200,148,55,0.18)] z-20"
      style={{
        background:
          "linear-gradient(175deg, rgba(36,22,9,0.9), rgba(15,9,5,0.86))",
        boxShadow:
          "0 0 0 1px rgba(200,148,55,0.06) inset, 0 16px 42px rgba(0,0,0,0.42)",
      }}
    >
      <h1
        className="cinzel-decorative text-2xl font-bold m-0 leading-none text-gold-text"
        style={{
          filter: "drop-shadow(0 2px 10px rgba(205,150,60,0.28))",
        }}
      >
        Bazaar JBSMatch
      </h1>
    </header>
  );
}
