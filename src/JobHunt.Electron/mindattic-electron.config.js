/** Options for `mindattic-electron` (build, dev, release); everything left out is the kit's default. */
export default {
  appName: "JobHunt",
  main: { bundle: [/^@mindattic\//] },
  builder: {
    appId: "com.mindattic.jobhunt",
    icon: "../../assets/jobhunt.ico",
    config: { productName: "JobHunt", executableName: "JobHunt.Electron" },
  },
};
